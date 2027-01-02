namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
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

/// <summary>Uma das exigências da etapa: como se monta e o grupo por cujos membros ela se repete, quando se repete.</summary>
internal sealed record FormaExigida(Func<DocumentoExigidoDeTeste, DocumentoExigidoDeTeste> Montar, string? Grupo = null);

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
    private DocumentoExigido? _outroDocumento;

    private ArquivosDoCadastroDeTeste(LeituraPelaRotaDeTeste leitura, DocumentoExigido exigencia, Guid ofertaCursoId) =>
        (Leitura, _exigencia, _ofertaCursoId) = (leitura, exigencia, ofertaCursoId);

    internal LeituraPelaRotaDeTeste Leitura { get; }

    /// <summary>O arquivo do outro documento entregue no envio do laudo, quando o processo o exige.</summary>
    internal ArquivoDaApresentacao? ArquivoDoOutroDocumento { get; private set; }

    internal Guid ExigenciaDoLaudo => _exigencia.Id;

    private CenarioDeDesignacaoParaAutorizacao Designacoes => Leitura.Cenario.Designacoes;

    /// <param name="condicao">A resposta que faz o laudo ser exigido; sem ela, ele é exigido de todos.</param>
    internal static Task<ArquivosDoCadastroDeTeste> CriarAsync(CascadingFixture fixture, CondicaoGatilho? condicao = null) =>
        CriarAsync(fixture, TipoDeBanca.Entrevista, processo => ExigirNaEtapa(processo, processo.Etapas.Single(), condicao));

    /// <summary>O mesmo laudo na banca que decide por votação.</summary>
    internal static Task<ArquivosDoCadastroDeTeste> CriarComVotacaoAsync(CascadingFixture fixture) => CriarAsync(
        fixture, TipoDeBanca.Entrevista, static processo => ExigirNaEtapa(processo, processo.Etapas.Single(), condicao: null), comVotacao: true);

    /// <summary>A foto pedida na etapa da heteroidentificação, com o cadastro na banca dela.</summary>
    internal static Task<ArquivosDoCadastroDeTeste> CriarComFotoAsync(CascadingFixture fixture) =>
        CriarAsync(fixture, TipoDeBanca.Heteroidentificacao, static processo =>
        {
            _ = PreAnaliseDeTeste.DeclararComAsTresBancas(processo);
            EtapaProcesso daFoto = processo.Etapas.Single(static etapa => etapa.Chave.Valor == "heteroidentificacao");
            return ExigirNaEtapa(processo, daFoto, PapelDoFormularioDeTeste.Inscricao,
                [new(static foto => foto.ComTipo("FOTO_FRENTE", "Foto de frente", "IDENTIFICACAO"))]);
        });

    /// <summary>O laudo é pedido no formulário da habilitação, que a pessoa envia depois de convocada.</summary>
    internal static Task<ArquivosDoCadastroDeTeste> CriarComLaudoNaConvocacaoAsync(CascadingFixture fixture) => CriarAsync(fixture, TipoDeBanca.Entrevista,
        static processo => ExigirNaEtapa(processo, processo.Etapas.Single(), condicao: null, PapelDoFormularioDeTeste.Habilitacao));

    /// <summary>
    /// O mesmo laudo da habilitação em um processo que o teste ainda completa antes de publicar. O documento que o teste devolve é
    /// entregue no mesmo envio, com um arquivo verificado.
    /// </summary>
    internal static async Task<ArquivosDoCadastroDeTeste> CriarComLaudoNaConvocacaoAsync(
        CascadingFixture fixture, Func<ProcessoSeletivo, DocumentoExigido, DocumentoExigido> completar)
    {
        DocumentoExigido outro = null!;
        ArquivosDoCadastroDeTeste cadastros = await CriarAsync(fixture, TipoDeBanca.Entrevista, processo =>
        {
            DocumentoExigido laudo = ExigirNaEtapa(processo, processo.Etapas.Single(), condicao: null, PapelDoFormularioDeTeste.Habilitacao);
            outro = completar(processo, laudo);
            return laudo;
        });
        cadastros._outroDocumento = outro;
        return cadastros;
    }

    /// <summary>
    /// A única etapa passa a ser a da análise documental, com o laudo pedido no formulário da habilitação, em um processo que o teste
    /// ainda completa antes de publicar.
    /// </summary>
    /// <param name="regraDosRecursos">A regra da banca de recurso da fase; sem ela, vale a do processo de teste.</param>
    internal static Task<ArquivosDoCadastroDeTeste> CriarNaAnaliseDocumentalDaHabilitacaoAsync(
        CascadingFixture fixture, Action<ProcessoSeletivo> completar, RegraDeDeliberacao? regraDosRecursos = null) =>
        CriarAsync(fixture, TipoDeBanca.AnaliseDocumental, processo =>
        {
            PreAnaliseDeTeste.DeclararSoAAnaliseDocumental(processo);
            DocumentoExigido laudo = ExigirNaEtapa(processo, processo.Etapas.Single(), condicao: null, PapelDoFormularioDeTeste.Habilitacao);
            completar(processo);
            return laudo;
        }, regraDosRecursos: regraDosRecursos);

    internal static async Task<ArquivosDoCadastroDeTeste> CriarNaAnaliseDocumentalComOutroDocumentoAsync(
        CascadingFixture fixture, Func<ProcessoSeletivo, DocumentoExigido, DocumentoExigido> completar)
    {
        DocumentoExigido outro = null!;
        ArquivosDoCadastroDeTeste cadastros = await CriarAsync(fixture, TipoDeBanca.AnaliseDocumental, processo =>
        {
            PreAnaliseDeTeste.DeclararSoAAnaliseDocumental(processo);
            DocumentoExigido laudo = ExigirNaEtapa(processo, processo.Etapas.Single(), null, PapelDoFormularioDeTeste.Habilitacao);
            outro = completar(processo, laudo);
            return laudo;
        });
        cadastros._outroDocumento = outro;
        return cadastros;
    }

    /// <summary>
    /// A análise documental, a heteroidentificação e a avaliação biopsicossocial ligadas à mesma pré-análise, com o laudo exigido na
    /// avaliação biopsicossocial e o cadastro na banca informada.
    /// </summary>
    internal static Task<ArquivosDoCadastroDeTeste> CriarComPreAnaliseAsync(CascadingFixture fixture, TipoDeBanca banca) =>
        CriarAsync(fixture, banca, static processo => ExigirNaEtapa(processo, PreAnaliseDeTeste.DeclararComAsTresBancas(processo), condicao: null));

    /// <summary>
    /// As mesmas três bancas, com o cadastro na análise documental e o laudo pedido na etapa dela só a quem responde o que a condição diz.
    /// </summary>
    internal static Task<ArquivosDoCadastroDeTeste> CriarNaAnaliseDocumentalAsync(CascadingFixture fixture, CondicaoGatilho condicao) =>
        CriarAsync(fixture, TipoDeBanca.AnaliseDocumental, processo =>
        {
            EtapaProcesso analise = processo.Etapas.Single();
            _ = PreAnaliseDeTeste.DeclararComAsTresBancas(processo);
            return ExigirNaEtapa(processo, analise, condicao);
        });

    /// <summary>A análise documental com várias exigências na etapa, cada uma montada a partir do mesmo ponto de partida.</summary>
    /// <param name="preparar">O que o processo precisa declarar antes das exigências, como o grupo que elas repetem.</param>
    internal static Task<ArquivosDoCadastroDeTeste> CriarNaAnaliseDocumentalAsync(
        CascadingFixture fixture, IReadOnlyList<FormaExigida> exigencias, Action<ProcessoSeletivo>? preparar = null) =>
        CriarAsync(fixture, TipoDeBanca.AnaliseDocumental, processo =>
        {
            preparar?.Invoke(processo);
            EtapaProcesso analise = processo.Etapas.Single();
            _ = PreAnaliseDeTeste.DeclararComAsTresBancas(processo);
            return ExigirNaEtapa(processo, analise, PapelDoFormularioDeTeste.Inscricao, exigencias);
        });

    /// <summary>Grava, no envio da inscrição, um membro do grupo, com o parentesco dele.</summary>
    internal async Task IncluirMembroAsync(CadastroComArquivos cadastro, string grupo, string membro, int ordem, string parentesco)
    {
        (Guid inscricao, Guid envio) = (cadastro.InscricaoId, await EnvioDaInscricaoAsync(cadastro));
        OcorrenciaDeGrupoDaInscricaoRecord ocorrencia = new()
        { Id = Guid.CreateVersion7(), InscricaoId = inscricao, PreenchimentoId = envio, GrupoCodigo = grupo, MembroId = membro, Ordem = ordem };
        RespostaDaInscricaoRecord resposta = Texto(inscricao, envio, CandidatoComoMembro.DadoParentesco, parentesco);
        resposta.OcorrenciaId = ocorrencia.Id;
        Designacoes.Contexto.OcorrenciasDeGrupoDaInscricao.Add(ocorrencia);
        Designacoes.Contexto.RespostasDaInscricao.Add(resposta);
        await Designacoes.Contexto.SaveChangesAsync();
    }

    private static async Task<ArquivosDoCadastroDeTeste> CriarAsync(
        CascadingFixture fixture, TipoDeBanca banca, Func<ProcessoSeletivo, DocumentoExigido> exigir, bool comVotacao = false,
        RegraDeDeliberacao? regraDosRecursos = null)
    {
        DocumentoExigido exigencia = null!;
        Guid ofertaCursoId = Guid.Empty;
        CenarioDeDesignacaoParaAutorizacao designacoes = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => AssuncaoPelaRotaDeTeste.CriarContexto(fixture), diasDeVigencia: 3650, declararNoProcesso: processo =>
            {
                exigencia = exigir(processo);
                ofertaCursoId = processo.DistribuicaoVagas.Single().OfertaCursoOrigemId;
            }, regraDaVotacao: comVotacao ? BancasDeTeste.Regra() : null, regrasDaFase: (regraDosRecursos, null));
        CenarioDeCadastrosDaBanca cenario = new(designacoes, await designacoes.BancaDaEtapaAsync(banca));
        return new(new(fixture, new AssuncaoPelaRotaDeTeste(fixture, cenario)), exigencia, ofertaCursoId);
    }

    /// <summary>O caminho do arquivo no cadastro, depois do da banca.</summary>
    internal static string Caminho(Guid cadastro, Guid arquivo) => $"{LeituraPelaRotaDeTeste.Cadastro(cadastro)}/arquivos/{arquivo}/acesso";

    /// <summary>
    /// Convoca uma nova inscrição com um arquivo por situação informada e deixa o cadastro com a pessoa designada ou, sem ela, com ninguém.
    /// </summary>
    internal Task<CadastroComArquivos> NovoAsync(DesignacaoNaBanca? com, params SituacaoDoArquivoDoCandidato[] situacoes) =>
        NovoAsync(com, comprovado: true, situacoes);

    /// <summary>O cadastro com um arquivo verificado que o comprovante do envio não lista.</summary>
    internal Task<CadastroComArquivos> NovoForaDoComprovanteAsync(DesignacaoNaBanca com) =>
        NovoAsync(com, comprovado: false, [SituacaoDoArquivoDoCandidato.Verificado]);

    private async Task<CadastroComArquivos> NovoAsync(DesignacaoNaBanca? com, bool comprovado, SituacaoDoArquivoDoCandidato[] situacoes)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(Designacoes.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        inscricao.VersaoFormularioId = Designacoes.VersaoId;
        Designacoes.Contexto.Add(inscricao);
        await Designacoes.Contexto.SaveChangesAsync();
        (Guid chamada, Guid convocacao) = await ConvocarAsync(inscricao.Id);
        IReadOnlyList<ArquivoDaApresentacao> arquivos = await EnviarAsync(inscricao, convocacao, comprovado, situacoes);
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
        .Where(preenchimento => preenchimento.InscricaoId == cadastro.InscricaoId
            && preenchimento.FormularioCodigo == FormulariosDoProcessoDeTeste.Inscricao)
        .Select(static preenchimento => preenchimento.Id).SingleAsync();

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

    private static DocumentoExigido ExigirNaEtapa(ProcessoSeletivo processo, EtapaProcesso etapa, CondicaoGatilho? condicao,
        PapelDoFormularioDeTeste formulario = PapelDoFormularioDeTeste.Inscricao) =>
        ExigirNaEtapa(processo, etapa, formulario, [new(laudo => (condicao is null ? laudo : laudo.Condicional([condicao]))
            .ComTipo(TipoDoDocumento, "Laudo médico", "SAUDE"))]);

    // O público é o da modalidade da convocação, que o cadastro já informa: assim nenhuma resposta da inscrição o deixa indefinido.
    private static DocumentoExigido ExigirNaEtapa(ProcessoSeletivo processo, EtapaProcesso etapa, PapelDoFormularioDeTeste formulario,
        IReadOnlyList<FormaExigida> formas)
    {
        PublicoDasEtapasDeTeste.Declarar(processo, etapa, "MODALIDADE_CONVOCACAO");
        // Um ponto de partida por exigência: o que ele traz, como a base legal e os formatos, passa a ser dela e não se compartilha.
        DocumentoExigidoDeTeste Partida() => DocumentoExigidoDeTeste.Novo().NaFase(processo.CronogramaFases.Single().Id).NaEtapa(etapa.Id)
            .NoFormulario(formulario).ComBasesLegais([DocumentoExigidoBaseLegal.Criar(
                "Lei 12.711/2012, art. 3º", TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido, null).Value!]);
        DocumentoExigido[] exigencias = [.. formas.Select(forma => forma.Montar(Partida()).Criar().Value!)];
        Result definida = processo.DefinirDocumentosExigidosNosFormulariosMinimos([.. exigencias.Select((exigencia, ordem) =>
            RegraDeComprovacao.CriarRegraDeDocumento(exigencia, ordem, grupoDoFormularioParaRepeticao: formas[ordem].Grupo).Value!)]);
        definida.IsSuccess.Should().BeTrue(definida.Error?.Message);
        return exigencias[0];
    }

    // O documento pertence ao envio do formulário que o pede: o da inscrição ou, quando é o da habilitação, o da convocação.
    private async Task<IReadOnlyList<ArquivoDaApresentacao>> EnviarAsync(
        InscricaoRecord inscricao, Guid convocacao, bool comprovado, SituacaoDoArquivoDoCandidato[] situacoes)
    {
        UniPlusDbContext contexto = Designacoes.Contexto;
        PreenchimentoDoFormularioRecord daInscricao = Envio(inscricao, FormulariosDoProcessoDeTeste.Inscricao, CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1));
        bool naInscricao = string.Equals(_exigencia.FormularioCodigo.Valor, daInscricao.FormularioCodigo, StringComparison.Ordinal);
        PreenchimentoDoFormularioRecord envio = naInscricao ? daInscricao : EnvioDaConvocacao(inscricao, convocacao);
        contexto.PreenchimentosDoFormulario.AddRange(naInscricao ? [daInscricao] : [daInscricao, envio]);
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(inscricao.Id, envio.Id, _exigencia, null, null).Value!;
        ArquivoDaApresentacao[] arquivos = [.. situacoes.Select((situacao, posicao) => Arquivo(documento, _exigencia, situacao, posicao))];
        (ApresentacaoDeDocumento[] documentos, ArquivoDaApresentacao[] entregues) = ComOOutroDocumento(documento, envio.Id, arquivos);
        contexto.ApresentacoesDeDocumento.AddRange(documentos);
        await contexto.SaveChangesAsync();
        contexto.ArquivosDaApresentacao.AddRange(entregues);
        EmitirComprovantes(inscricao, daInscricao, naInscricao ? null : envio, Comprovar(documentos, comprovado ? entregues : []));
        await contexto.SaveChangesAsync();
        return arquivos;
    }

    private (ApresentacaoDeDocumento[], ArquivoDaApresentacao[]) ComOOutroDocumento(
        ApresentacaoDeDocumento laudo, Guid envio, ArquivoDaApresentacao[] arquivos)
    {
        if (_outroDocumento is null) return ([laudo], arquivos);
        ApresentacaoDeDocumento outro = ApresentacaoDeDocumento.Criar(laudo.InscricaoId, envio, _outroDocumento, null, null).Value!;
        ArquivoDoOutroDocumento = Arquivo(outro, _outroDocumento, SituacaoDoArquivoDoCandidato.Verificado, posicao: arquivos.Length);
        return ([laudo, outro], [.. arquivos, ArquivoDoOutroDocumento]);
    }

    /// <summary>Os documentos como o comprovante os lista: de cada um, os arquivos verificados.</summary>
    internal static DocumentoDoComprovante[] Comprovar(
        IReadOnlyCollection<ApresentacaoDeDocumento> documentos, IReadOnlyCollection<ArquivoDaApresentacao> arquivos) =>
        [.. documentos.Select(documento => new DocumentoDoComprovante(documento.ExigenciaId, "DOCUMENTO", "Documento", true, "SATISFEITA",
            documento.MembroId, null, [.. arquivos
                .Where(arquivo => arquivo.ApresentacaoId == documento.Id && arquivo.Situacao == SituacaoDoArquivoDoCandidato.Verificado)
                .Select(static arquivo => new ArquivoDoComprovante(arquivo.HashSha256!, arquivo.TamanhoBytes!.Value, "PDF"))]))];

    // Os documentos vão no comprovante do envio que os trouxe: o da convocação ou, sem ele, o da inscrição.
    private void EmitirComprovantes(InscricaoRecord inscricao, PreenchimentoDoFormularioRecord daInscricao,
        PreenchimentoDoFormularioRecord? daConvocacao, DocumentoDoComprovante[] documentos)
    {
        Designacoes.Contexto.ComprovantesInscricao.Add(ComprovanteInscricao.Emitir(inscricao.Id, inscricao.NumeroInscricao!, daInscricao.EnviadoEm!.Value,
            SemRespostas(), CenarioDaInscricaoGravada.Respostas(), daConvocacao is null ? documentos : [], ModalidadesDoEnvio.DoComprovante(null, null)));
        if (daConvocacao is null) return;
        ConvocacaoDoComprovante convocacao = new(daConvocacao.ConvocacaoId!.Value, daConvocacao.FormularioCodigo!, Designacoes.VersaoId,
            new(daConvocacao.ModalidadeCodigo!, daConvocacao.ModalidadeNome!), Vinculo: null);
        Designacoes.Contexto.ComprovantesInscricao.Add(ComprovanteInscricao.EmitirDaConvocacao(inscricao.Id, inscricao.NumeroInscricao!,
            daConvocacao.EnviadoEm!.Value, SemRespostas(), CenarioDaInscricaoGravada.Respostas(), documentos, convocacao));
    }

    private PreenchimentoDoFormularioRecord EnvioDaConvocacao(InscricaoRecord inscricao, Guid convocacao)
    {
        PreenchimentoDoFormularioRecord envio = Envio(inscricao, _exigencia.FormularioCodigo.Valor, EnvioNaConvocacao);
        (envio.ConvocacaoId, envio.ModalidadeCodigo, envio.ModalidadeNome) = (convocacao, Ampla, "Ampla concorrência");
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

    private static ArquivoDaApresentacao Arquivo(
        ApresentacaoDeDocumento documento, DocumentoExigido exigencia, SituacaoDoArquivoDoCandidato situacao, int posicao)
    {
        RelogioFixo relogio = new(CenarioDeDesignacaoParaAutorizacao.Inicio.AddMinutes(posicao));
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), documento.InscricaoId,
            exigencia, "application/pdf", 1024, relogio, TimeSpan.FromMinutes(15)).Value!;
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
