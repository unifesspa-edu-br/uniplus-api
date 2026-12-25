namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Chamada = Unifesspa.UniPlus.Ingresso.Domain.Entities.Chamada;

/// <summary>
/// A banca que deixa a pessoa escolher o cadastro, numa etapa que exige um documento de cada classe de proteção, e o cadastro
/// ainda disponível de quem enviou todos e teve o período de envio encerrado.
/// </summary>
internal sealed class CadastroComCadaClasseDeProtecaoDeTeste : IAsyncDisposable
{
    private const string Ampla = "AC";

    private readonly DocumentoExigido[] _exigencias;
    private readonly Guid _ofertaCursoId;

    private CadastroComCadaClasseDeProtecaoDeTeste(LeituraPelaRotaDeTeste leitura, DocumentoExigido[] exigencias, Guid ofertaCursoId) =>
        (Leitura, _exigencias, _ofertaCursoId) = (leitura, exigencias, ofertaCursoId);

    internal LeituraPelaRotaDeTeste Leitura { get; }

    private CenarioDeDesignacaoParaAutorizacao Designacoes => Leitura.Cenario.Designacoes;

    internal static async Task<CadastroComCadaClasseDeProtecaoDeTeste> CriarAsync(CascadingFixture fixture)
    {
        DocumentoExigido[] exigencias = [];
        Guid oferta = Guid.Empty;
        CenarioDeDesignacaoParaAutorizacao designacoes = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => AssuncaoPelaRotaDeTeste.CriarContexto(fixture), diasDeVigencia: 3650,
            declararNaBancaDaEtapa: PermitirAEscolha, declararNoProcesso: processo =>
                (exigencias, oferta) = (ExigirUmaDeCadaClasse(processo), processo.DistribuicaoVagas.Single().OfertaCursoOrigemId));
        CenarioDeCadastrosDaBanca cenario = new(designacoes, await designacoes.BancaDaEtapaAsync());
        return new(new(fixture, new AssuncaoPelaRotaDeTeste(fixture, cenario)), exigencias, oferta);
    }

    /// <summary>Convoca uma inscrição com um arquivo por exigência e deixa o cadastro disponível.</summary>
    internal async Task<(Guid CadastroId, Guid[] Arquivos)> NovoDisponivelAsync()
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(Designacoes.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        inscricao.VersaoFormularioId = Designacoes.VersaoId;
        Designacoes.Contexto.Add(inscricao);
        await Designacoes.Contexto.SaveChangesAsync();
        (Guid chamada, Guid convocacao) = await ConvocarAsync(inscricao.Id);
        Guid[] arquivos = await EnviarAsync(inscricao);
        return (await EncaminharAsync(chamada, convocacao, inscricao.Id), arquivos);
    }

    public ValueTask DisposeAsync() => Leitura.DisposeAsync();

    private static void PermitirAEscolha(BancaDaEtapa banca) =>
        banca.DeclararDistribuicaoDosCadastros(null, "ESCOLHA_DO_AVALIADOR", "Entrevista").IsSuccess.Should().BeTrue();

    private static DocumentoExigido[] ExigirUmaDeCadaClasse(ProcessoSeletivo processo)
    {
        EtapaProcesso etapa = processo.Etapas.Single();
        PublicoDasEtapasDeTeste.Declarar(processo, etapa, "MODALIDADE_CONVOCACAO");
        Guid fase = processo.CronogramaFases.Single().Id;
        DocumentoExigido[] exigencias = [.. Enum.GetValues<ClassificacaoDeProtecao>().Select(classe => Exigencia(fase, etapa.Id, classe))];
        Result definida = processo.DefinirDocumentosExigidosNosFormulariosMinimos(
            [.. exigencias.Select(static (exigencia, ordem) => RegraDeComprovacao.CriarRegraDeDocumento(exigencia, ordem).Value!)]);
        definida.IsSuccess.Should().BeTrue(definida.Error?.Message);
        return exigencias;
    }

    private static DocumentoExigido Exigencia(Guid fase, Guid etapa, ClassificacaoDeProtecao classe) =>
        DocumentoExigidoDeTeste.Novo().NaFase(fase).NaEtapa(etapa).NoFormulario(PapelDoFormularioDeTeste.Inscricao)
            .ComTipo($"DOC_{classe}".ToUpperInvariant(), $"Documento de teste {classe}", "SAUDE")
            .ComProtecao(ProtecaoDoDocumentoDeTeste.De(classe))
            .ComBasesLegais([DocumentoExigidoBaseLegal.Criar(
                "Lei 12.711/2012, art. 3º", TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido, null).Value!])
            .Criar().Value!;

    private async Task<Guid[]> EnviarAsync(InscricaoRecord inscricao)
    {
        UniPlusDbContext contexto = Designacoes.Contexto;
        PreenchimentoDoFormularioRecord envio = IncluirEnvioDaInscricao(inscricao);
        ApresentacaoDeDocumento[] documentos = [.. _exigencias.Select(exigencia =>
            ApresentacaoDeDocumento.Criar(inscricao.Id, envio.Id, exigencia, null, null).Value!)];
        contexto.ApresentacoesDeDocumento.AddRange(documentos);
        await contexto.SaveChangesAsync();
        ArquivoDaApresentacao[] arquivos = [.. documentos.Select((documento, posicao) => Arquivo(documento, _exigencias[posicao], posicao))];
        contexto.ArquivosDaApresentacao.AddRange(arquivos);
        EmitirComprovante(inscricao, envio, ArquivosDoCadastroDeTeste.Comprovar(documentos, arquivos));
        await contexto.SaveChangesAsync();
        return [.. arquivos.Select(static arquivo => arquivo.Id)];
    }

    private PreenchimentoDoFormularioRecord IncluirEnvioDaInscricao(InscricaoRecord inscricao)
    {
        PreenchimentoDoFormularioRecord envio = Envio(inscricao);
        Designacoes.Contexto.PreenchimentosDoFormulario.Add(envio);
        return envio;
    }

    private void EmitirComprovante(InscricaoRecord inscricao, PreenchimentoDoFormularioRecord envio, DocumentoDoComprovante[] documentos)
    {
        PreenchimentoDoCandidato semRespostas = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            CenarioDaInscricaoGravada.Respostas(), CenarioDaInscricaoGravada.SemGrupos(), []);
        Designacoes.Contexto.ComprovantesInscricao.Add(ComprovanteInscricao.Emitir(inscricao.Id, inscricao.NumeroInscricao!, envio.EnviadoEm!.Value,
            semRespostas, CenarioDaInscricaoGravada.Respostas(), documentos, ModalidadesDoEnvio.DoComprovante(null, null)));
    }

    private PreenchimentoDoFormularioRecord Envio(InscricaoRecord inscricao) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao.Id,
        FormularioCodigo = FormulariosDoProcessoDeTeste.Inscricao,
        FaseChave = "fase",
        VersaoConfiguracaoId = Designacoes.VersaoId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Enviado,
        EnviadoEm = CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1),
        CreatedAt = CenarioDeDesignacaoParaAutorizacao.Inicio,
    };

    private static ArquivoDaApresentacao Arquivo(ApresentacaoDeDocumento documento, DocumentoExigido exigencia, int posicao)
    {
        RelogioFixo relogio = new(CenarioDeDesignacaoParaAutorizacao.Inicio.AddMinutes(posicao));
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id),
            documento.InscricaoId, exigencia, "application/pdf", 1024, relogio, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("\"etag\"", relogio).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, new string((char)('a' + posicao), 64), FormatoPermitido.Pdf).Should().BeTrue();
        return arquivo;
    }

    private async Task<(Guid Chamada, Guid Convocacao)> ConvocarAsync(Guid inscricaoId)
    {
        Chamada chamada = ProcessoComHabilitacaoDeTeste.NovaChamada(Designacoes.ProcessoId, Designacoes.VersaoId, "fase", 1);
        IReadOnlyList<Guid> convocacoes = await ProcessoComHabilitacaoDeTeste.GravarChamadaAsync(
            Designacoes.Contexto, chamada, () => ProcessoComHabilitacaoDeTeste.Grupo(_ofertaCursoId, Ampla), [inscricaoId]);
        return (chamada.Id, convocacoes.Single());
    }

    private async Task<Guid> EncaminharAsync(Guid chamada, Guid convocacao, Guid inscricaoId)
    {
        await EncaminhamentosDeTeste.IncluirDaChamadaAsync(
            Designacoes, Designacoes.VersaoId, chamada, new(convocacao, inscricaoId, Ampla), Leitura.Cenario.Banca.BancaId);
        await Designacoes.Contexto.SaveChangesAsync();
        Guid encaminhamento = Designacoes.Contexto.EncaminhamentosDaConvocacao.Local.Single(e => e.ConvocacaoId == convocacao).Id;
        return Designacoes.Contexto.AvaliacoesDaConvocacao.Local.Single(a => a.EncaminhamentoId == encaminhamento).Id;
    }
}
