namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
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

/// <summary>Um cadastro que a banca analisa, com os arquivos que a pessoa enviou na inscrição ou na convocação.</summary>
internal sealed record CadastroComArquivos(Guid CadastroId, Guid InscricaoId, IReadOnlyList<ArquivoDaApresentacao> Arquivos);

/// <summary>
/// O processo em que a etapa da banca exige um laudo de quem foi convocado na ampla concorrência, e as inscrições convocadas que o
/// enviaram, com a chamada gravada pelas entidades do Ingresso.
/// </summary>
internal sealed class ArquivosDoCadastroDeTeste : IAsyncDisposable
{
    private const string Ampla = "AC";
    private const string TipoDoDocumento = "LAUDO";

    /// <summary>Quando a pessoa envia o formulário da convocação, depois do envio da inscrição.</summary>
    internal static readonly DateTimeOffset EnvioNaConvocacao = ProcessoComHabilitacaoDeTeste.InicioDoEnvio.AddDays(1);

    private readonly DocumentoExigido _exigencia;
    private readonly Guid _ofertaCursoId;
    private int _chamadas;

    private ArquivosDoCadastroDeTeste(LeituraPelaRotaDeTeste leitura, DocumentoExigido exigencia, Guid ofertaCursoId) =>
        (Leitura, _exigencia, _ofertaCursoId) = (leitura, exigencia, ofertaCursoId);

    internal LeituraPelaRotaDeTeste Leitura { get; }

    private CenarioDeDesignacaoParaAutorizacao Designacoes => Leitura.Cenario.Designacoes;

    /// <param name="condicao">A resposta que faz o laudo ser exigido; sem ela, ele é exigido de todos.</param>
    internal static Task<ArquivosDoCadastroDeTeste> CriarAsync(CascadingFixture fixture, CondicaoGatilho? condicao = null) =>
        CriarAsync(fixture, TipoDeBanca.Entrevista, processo => ExigirNaEtapa(processo, processo.Etapas.Single(), condicao));

    /// <summary>O mesmo laudo na banca que decide por votação.</summary>
    internal static Task<ArquivosDoCadastroDeTeste> CriarComVotacaoAsync(CascadingFixture fixture) => CriarAsync(
        fixture, TipoDeBanca.Entrevista, static processo => ExigirNaEtapa(processo, processo.Etapas.Single(), condicao: null), comVotacao: true);

    /// <summary>O laudo é pedido no formulário da habilitação, que a pessoa envia depois de convocada.</summary>
    internal static Task<ArquivosDoCadastroDeTeste> CriarComLaudoNaConvocacaoAsync(CascadingFixture fixture) => CriarAsync(fixture, TipoDeBanca.Entrevista,
        static processo => ExigirNaEtapa(processo, processo.Etapas.Single(), condicao: null, PapelDoFormularioDeTeste.Habilitacao));

    /// <summary>
    /// A análise documental, a heteroidentificação e a avaliação biopsicossocial ligadas à mesma pré-análise, com o laudo exigido na
    /// avaliação biopsicossocial e o cadastro na banca informada.
    /// </summary>
    internal static Task<ArquivosDoCadastroDeTeste> CriarComPreAnaliseAsync(CascadingFixture fixture, TipoDeBanca banca) =>
        CriarAsync(fixture, banca, static processo => ExigirNaEtapa(processo, PreAnaliseDeTeste.DeclararComAsTresBancas(processo), condicao: null));

    private static async Task<ArquivosDoCadastroDeTeste> CriarAsync(
        CascadingFixture fixture, TipoDeBanca banca, Func<ProcessoSeletivo, DocumentoExigido> exigir, bool comVotacao = false)
    {
        DocumentoExigido exigencia = null!;
        Guid ofertaCursoId = Guid.Empty;
        CenarioDeDesignacaoParaAutorizacao designacoes = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => AssuncaoPelaRotaDeTeste.CriarContexto(fixture), diasDeVigencia: 3650, declararNoProcesso: processo =>
            {
                exigencia = exigir(processo);
                ofertaCursoId = processo.DistribuicaoVagas.Single().OfertaCursoOrigemId;
            }, comVotacaoNaBancaDaEtapa: comVotacao);
        CenarioDeCadastrosDaBanca cenario = new(designacoes, await designacoes.BancaDaEtapaAsync(banca));
        return new(new(fixture, new AssuncaoPelaRotaDeTeste(fixture, cenario)), exigencia, ofertaCursoId);
    }

    /// <summary>O caminho do arquivo no cadastro, depois do da banca.</summary>
    internal static string Caminho(Guid cadastro, Guid arquivo) => $"{LeituraPelaRotaDeTeste.Cadastro(cadastro)}/arquivos/{arquivo}/acesso";

    /// <summary>
    /// Convoca uma nova inscrição com um arquivo por situação informada e deixa o cadastro com a pessoa designada ou, sem ela, com ninguém.
    /// </summary>
    internal async Task<CadastroComArquivos> NovoAsync(DesignacaoNaBanca? com, params SituacaoDoArquivoDoCandidato[] situacoes)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(Designacoes.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        inscricao.VersaoFormularioId = Designacoes.VersaoId;
        Designacoes.Contexto.Add(inscricao);
        await Designacoes.Contexto.SaveChangesAsync();
        (Guid chamada, Guid convocacao) = await ConvocarAsync(inscricao.Id);
        IReadOnlyList<ArquivoDaApresentacao> arquivos = await EnviarAsync(inscricao, convocacao, situacoes);
        return new(await EncaminharAsync(chamada, convocacao, inscricao.Id, com), inscricao.Id, arquivos);
    }

    /// <summary>Grava, no envio da inscrição, a opção que a pessoa respondeu.</summary>
    internal async Task ResponderAsync(CadastroComArquivos cadastro, string dado, string opcao)
    {
        RespostaDaInscricaoRecord resposta = Resposta(cadastro.InscricaoId, await EnvioDaInscricaoAsync(cadastro), dado, TipoDoValorDeResposta.Opcao);
        resposta.ValorCodigo = opcao;
        Designacoes.Contexto.RespostasDaInscricao.Add(resposta);
        await Designacoes.Contexto.SaveChangesAsync();
    }

    /// <summary>Grava, no envio da inscrição, os dois nomes, com a escolha do social, e o CPF da pessoa candidata.</summary>
    /// <remarks>Os valores vão na coluna de texto, sem cifra, que a leitura aceita: os testes são sobre o que a banca recebe, não sobre a decifragem.</remarks>
    internal async Task IdentificarAsync(CadastroComArquivos cadastro)
    {
        (Guid inscricao, Guid envio) = (cadastro.InscricaoId, await EnvioDaInscricaoAsync(cadastro));
        RespostaDaInscricaoRecord prefere = Resposta(inscricao, envio, "DESEJA_NOME_SOCIAL", TipoDoValorDeResposta.SimOuNao);
        prefere.ValorSimOuNao = true;
        Designacoes.Contexto.RespostasDaInscricao.AddRange(prefere, Texto(inscricao, envio, "NOME", PersonasDeTeste.NomeFernandaDrumond),
            Texto(inscricao, envio, "NOME_SOCIAL", PersonasDeTeste.NomeSocialFernandaDrumond),
            Texto(inscricao, envio, "CPF", PersonasDeTeste.FernandaDrumond.Valor));
        await Designacoes.Contexto.SaveChangesAsync();
    }

    private Task<Guid> EnvioDaInscricaoAsync(CadastroComArquivos cadastro) => Designacoes.Contexto.PreenchimentosDoFormulario
        .Where(preenchimento => preenchimento.InscricaoId == cadastro.InscricaoId).Select(static preenchimento => preenchimento.Id).SingleAsync();

    private static RespostaDaInscricaoRecord Texto(Guid inscricao, Guid envio, string dado, string valor)
    {
        RespostaDaInscricaoRecord resposta = Resposta(inscricao, envio, dado, TipoDoValorDeResposta.Texto);
        resposta.ValorTexto = valor;
        return resposta;
    }

    private static RespostaDaInscricaoRecord Resposta(Guid inscricao, Guid envio, string dado, TipoDoValorDeResposta tipo) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao,
        PreenchimentoId = envio,
        DadoCodigo = dado,
        Origem = OrigemDaResposta.Informada,
        Tipo = tipo,
    };

    public ValueTask DisposeAsync() => Leitura.DisposeAsync();

    // O público é o da modalidade da convocação, que o cadastro já informa: assim nenhuma resposta da inscrição o deixa indefinido.
    private static DocumentoExigido ExigirNaEtapa(ProcessoSeletivo processo, EtapaProcesso etapa, CondicaoGatilho? condicao,
        PapelDoFormularioDeTeste formulario = PapelDoFormularioDeTeste.Inscricao)
    {
        PublicoDasEtapasDeTeste.Declarar(processo, etapa, "MODALIDADE_CONVOCACAO");
        DocumentoExigidoDeTeste laudo = DocumentoExigidoDeTeste.Novo().NaFase(processo.CronogramaFases.Single().Id).NaEtapa(etapa.Id)
            .NoFormulario(formulario);
        DocumentoExigido exigencia = (condicao is null ? laudo : laudo.Condicional([condicao]))
            .ComTipo(TipoDoDocumento, "Laudo médico", "SAUDE").ComBasesLegais([DocumentoExigidoBaseLegal.Criar(
                "Lei 12.711/2012, art. 3º", TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido, null).Value!]).Criar().Value!;
        Result definida = processo.DefinirDocumentosExigidosNosFormulariosMinimos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]);
        definida.IsSuccess.Should().BeTrue(definida.Error?.Message);
        return exigencia;
    }

    // O documento pertence ao envio do formulário que o pede: o da inscrição ou, quando é o da habilitação, o da convocação.
    private async Task<IReadOnlyList<ArquivoDaApresentacao>> EnviarAsync(
        InscricaoRecord inscricao, Guid convocacao, SituacaoDoArquivoDoCandidato[] situacoes)
    {
        UniPlusDbContext contexto = Designacoes.Contexto;
        PreenchimentoDoFormularioRecord envio = IncluirEnvioDaInscricao(inscricao);
        if (!string.Equals(_exigencia.FormularioCodigo.Valor, envio.FormularioCodigo, StringComparison.Ordinal))
        {
            envio = IncluirEnvioDaConvocacao(inscricao, convocacao);
        }

        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(inscricao.Id, envio.Id, _exigencia, null, null).Value!;
        ArquivoDaApresentacao[] arquivos = [.. situacoes.Select((situacao, posicao) => Arquivo(documento, situacao, posicao))];
        contexto.ApresentacoesDeDocumento.Add(documento);
        await contexto.SaveChangesAsync();
        contexto.ArquivosDaApresentacao.AddRange(arquivos);
        await contexto.SaveChangesAsync();
        return arquivos;
    }

    private PreenchimentoDoFormularioRecord IncluirEnvioDaInscricao(InscricaoRecord inscricao)
    {
        PreenchimentoDoFormularioRecord envio = Envio(inscricao, FormulariosDoProcessoDeTeste.Inscricao, CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1));
        Designacoes.Contexto.PreenchimentosDoFormulario.Add(envio);
        Designacoes.Contexto.ComprovantesInscricao.Add(ComprovanteInscricao.Emitir(inscricao.Id, inscricao.NumeroInscricao!, envio.EnviadoEm!.Value,
            SemRespostas(), CenarioDaInscricaoGravada.Respostas(), [], ModalidadesDoEnvio.DoComprovante(null, null)));
        return envio;
    }

    private PreenchimentoDoFormularioRecord IncluirEnvioDaConvocacao(InscricaoRecord inscricao, Guid convocacao)
    {
        ModalidadeDoPreenchimento modalidade = new(Ampla, "Ampla concorrência");
        PreenchimentoDoFormularioRecord envio = Envio(inscricao, _exigencia.FormularioCodigo.Valor, EnvioNaConvocacao);
        (envio.ConvocacaoId, envio.ModalidadeCodigo, envio.ModalidadeNome) = (convocacao, modalidade.Codigo, modalidade.Nome);
        Designacoes.Contexto.PreenchimentosDoFormulario.Add(envio);
        Designacoes.Contexto.ComprovantesInscricao.Add(ComprovanteInscricao.EmitirDaConvocacao(inscricao.Id, inscricao.NumeroInscricao!, EnvioNaConvocacao,
            SemRespostas(), CenarioDaInscricaoGravada.Respostas(), [], new(convocacao, envio.FormularioCodigo!, Designacoes.VersaoId, modalidade)));
        return envio;
    }

    private static PreenchimentoDoCandidato SemRespostas() => PreenchimentoDoCandidato.Criar(
        OpcoesDeCursoDaInscricao.Reidratar(null, null), CenarioDaInscricaoGravada.Respostas(), CenarioDaInscricaoGravada.SemGrupos(), []);

    private PreenchimentoDoFormularioRecord Envio(InscricaoRecord inscricao, string formulario, DateTimeOffset enviadoEm) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao.Id,
        FormularioCodigo = formulario,
        FaseChave = "fase",
        VersaoConfiguracaoId = Designacoes.VersaoId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Enviado,
        EnviadoEm = enviadoEm,
        CreatedAt = CenarioDeDesignacaoParaAutorizacao.Inicio,
    };

    private ArquivoDaApresentacao Arquivo(ApresentacaoDeDocumento documento, SituacaoDoArquivoDoCandidato situacao, int posicao)
    {
        RelogioFixo relogio = new(CenarioDeDesignacaoParaAutorizacao.Inicio.AddMinutes(posicao));
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), documento.InscricaoId,
            _exigencia, "application/pdf", 1024, relogio, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("\"etag\"", relogio).IsSuccess.Should().BeTrue();
        if (situacao == SituacaoDoArquivoDoCandidato.Verificado)
        {
            arquivo.RegistrarVerificado(1024, new string((char)('a' + posicao), 64), FormatoPermitido.Pdf).Should().BeTrue();
        }
        arquivo.Situacao.Should().Be(situacao);
        return arquivo;
    }

    private async Task<(Guid Chamada, Guid Convocacao)> ConvocarAsync(Guid inscricaoId)
    {
        Chamada chamada = ProcessoComHabilitacaoDeTeste.NovaChamada(Designacoes.ProcessoId, Designacoes.VersaoId, "fase", ++_chamadas);
        IReadOnlyList<Guid> convocacoes = await ProcessoComHabilitacaoDeTeste.GravarChamadaAsync(
            Designacoes.Contexto, chamada, () => ProcessoComHabilitacaoDeTeste.Grupo(_ofertaCursoId, Ampla), [inscricaoId]);
        return (chamada.Id, convocacoes.Single());
    }

    private async Task<Guid> EncaminharAsync(Guid chamada, Guid convocacao, Guid inscricaoId, DesignacaoNaBanca? com)
    {
        await EncaminhamentosDeTeste.IncluirDaChamadaAsync(
            Designacoes, Designacoes.VersaoId, chamada, new(convocacao, inscricaoId, Ampla), Leitura.Cenario.Banca.BancaId);
        await Designacoes.Contexto.SaveChangesAsync();
        Guid encaminhamento = Designacoes.Contexto.EncaminhamentosDaConvocacao.Local.Single(e => e.ConvocacaoId == convocacao).Id;
        AvaliacaoDaConvocacao avaliacao = Designacoes.Contexto.AvaliacoesDaConvocacao.Local.Single(a => a.EncaminhamentoId == encaminhamento);
        if (com is null) return avaliacao.Id;
        Designacoes.Contexto.Add(avaliacao.Assumir(com, DateTimeOffset.UtcNow).Value!);
        await Designacoes.Contexto.SaveChangesAsync();
        return avaliacao.Id;
    }
}
