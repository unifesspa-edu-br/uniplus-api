namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>
/// Processo com a versão congelada e três exigências documentais (duas da fase da inscrição, uma de
/// outra fase), com as portas substituídas, para os testes dos passos do envio de documento da inscrição.
/// </summary>
internal sealed class CenarioDosDocumentosDaInscricaoDeTeste
{
    private const string Grupo = "DEPENDENTES";

    public CenarioDosDocumentosDaInscricaoDeTeste()
    {
        (VersaoConfiguracao versao, ConfiguracaoPublicada conforme) = DivulgacaoDeTeste.VersaoConforme(ProcessoId);
        FaseCronograma faseDaInscricao = conforme.Cronograma.CronogramaFases.Single(static fase => fase.ColetaInscricao);
        FaseCronograma outraFase = Fase(2, "HABILITACAO", coletaInscricao: false);
        Laudo = Exigencia("LAUDO", faseDaInscricao.Id);
        Certidao = Exigencia("CERTIDAO", faseDaInscricao.Id);
        DeOutraFase = Exigencia("RESULTADO", outraFase.Id);
        Versao = versao;
        Configuracao = ConfiguracaoComDocumentos(conforme, faseDaInscricao, outraFase);
        DivulgacaoDeTeste.ConfigurarVersao(Processos, Codecs, versao, Configuracao);
        Processos.ObterVersaoAtualAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(versao);
        ConfigurarRepositorios();
    }

    public Guid ProcessoId { get; } = Guid.CreateVersion7();
    public Cpf Dono { get; } = PersonasDeTeste.KevinCarvalho;
    public Guid VersaoId => Versao.Id;
    public VersaoConfiguracao Versao { get; }
    public ConfiguracaoPublicada Configuracao { get; }
    public DocumentoExigido Laudo { get; }
    public DocumentoExigido Certidao { get; }
    public DocumentoExigido DeOutraFase { get; }
    public IConsultasDaInscricaoDoDono Consultas { get; } = Substitute.For<IConsultasDaInscricaoDoDono>();
    public IInscricaoRepository Inscricoes { get; } = Substitute.For<IInscricaoRepository>();
    public IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    public IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();
    public ICorrecaoPendenteRepository Correcoes { get; } = Substitute.For<ICorrecaoPendenteRepository>();
    public IDocumentoDaInscricaoRepository Documentos { get; } = Substitute.For<IDocumentoDaInscricaoRepository>();
    public IArquivosAApagarRepository ArquivosAApagar { get; } = Substitute.For<IArquivosAApagarRepository>();
    public IArquivoDoCandidatoStorage Armazenamento { get; } = Substitute.For<IArquivoDoCandidatoStorage>();
    public IUnitOfWork UnidadeDeTrabalho { get; } = Substitute.For<IUnitOfWork>();

    internal static DocumentoExigido Exigencia(string codigo, Guid faseId = default) => DocumentoExigidoDeTeste.Novo()
        .NaFase(faseId == Guid.Empty ? Guid.CreateVersion7() : faseId)
        .ComTipo(codigo, codigo, "PESSOAL")
        .Facultativa()
        .ComFormatos(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!)
        .Criar().Value!;

    public Inscricao Rascunho(params string[] dependentes)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new(StringComparer.Ordinal)
        {
            [Grupo] = [.. dependentes.Select(id => new OcorrenciaDeGrupoInscricao(id, new Dictionary<string, JsonElement>(StringComparer.Ordinal)))],
        };
        Inscricao inscricao = Inscricao.Reidratar(Guid.CreateVersion7(), ProcessoId,
            TitularDaInscricao.Reidratar(Dono, "conta-1", "https://issuer"),
            EstadoDaInscricao.Reidratar(SituacaoInscricao.Rascunho, null, CancelamentoDaInscricao.Reidratar(null, null, null)),
            FormularioDaInscricao.Reidratar(VersaoId, PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(StringComparer.Ordinal), grupos, []),
                new Dictionary<string, JsonElement>(StringComparer.Ordinal), new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal), FormulariosDasRespostas.Vazio), 3, new DatasDeGravacaoDaInscricao(default, null));
        Consultas.ConfigurarLeituraDoDono(inscricao);
        return inscricao;
    }

    public Inscricao ComFormularioEnviado()
    {
        Inscricao inscricao = InscricaoEnviadaDeTeste.Enviar(Rascunho());
        Dictionary<string, Guid> enviados = new(StringComparer.Ordinal) { [Laudo.FormularioCodigo.Valor] = Guid.NewGuid() };
        Correcoes.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>())
            .Returns(new CorrecoesDaInscricao(inscricao.Id, enviados, []));
        return inscricao;
    }

    public async Task<ContextoDaVersaoFixada> ContextoAsync() =>
        (await new ContextoDaVersaoFixadaResolver(Processos, Codecs)
            .ResolverAsync(VersaoId, ProcessoId, null, null, CancellationToken.None)).Value!;

    public PrazoDoFormularioResolver ResolverPrazo() => new(Processos, Codecs);

    public PermissaoParaAlterarArquivosResolver ResolverPermissao() =>
        new(Processos, Codecs, new PeriodoDaInscricaoResolver(Processos, Codecs, DivulgacaoDeTeste.Fuso()), DivulgacaoDeTeste.Fuso());

    public VersaoConfiguracao RetificarPrazoDoFormulario(CodigoDoFormulario codigo, DateTimeOffset fim)
    {
        ColetaDeclarada coleta = Configuracao.Coleta;
        ColetaDeclarada novaColeta = new(coleta.Campos, coleta.GruposColetados,
            [.. coleta.Formularios.Select(f => CopiarFormulario(f, Configuracao))],
            coleta.TermosExigidos, coleta.OpcoesDeclaradas, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
        novaColeta.Formularios.Single(f => f.Codigo == codigo).DeclararPrazoDeEnvio(new JanelaDeTempo(null, fim));
        ConfiguracaoPublicada nova = new(Configuracao.Cronograma, Configuracao.Avaliacao, Configuracao.Vagas,
            Configuracao.Exigencias, novaColeta, Configuracao.DivulgacaoETaxa, Configuracao.IdentificadorLegivel);
        return Divulgar(nova);
    }

    /// <summary>A inscrição continua na versão dela, e o processo passa a ter como atual uma nova, com esta configuração.</summary>
    public VersaoConfiguracao Divulgar(ConfiguracaoPublicada nova)
    {
        DocumentoCongelado documento = new(Versao.ConfiguracaoCongeladaCanonica, Versao.SchemaVersion, Versao.AlgoritmoHash, Versao.AtoCriadorHash);
        VersaoConfiguracao retificada = VersaoConfiguracao.Suceder(Versao, documento, Guid.NewGuid(), "conta-1", Versao.VigenteAPartirDe.AddSeconds(1));
        DivulgacaoDeTeste.ConfigurarDivulgada(Processos, Codecs, retificada, nova);
        Processos.ObterVersaoAtualAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(retificada);
        Processos.ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([Versao, retificada]);
        return retificada;
    }

    public void TirarOGrupoDaInscricaoNaVersaoDela() =>
        DivulgacaoDeTeste.ConfigurarVersao(Processos, Codecs, Versao, ConfiguracaoComOGrupoForaDaInscricao());

    /// <summary>A versão continua com o grupo, mas num formulário de fase que não coleta inscrição.</summary>
    public ConfiguracaoPublicada ConfiguracaoComOGrupoForaDaInscricao()
    {
        ColetaDeclarada coleta = Configuracao.Coleta;
        FormularioProcesso daOutraFase = FormularioDaOutraFase();
        GrupoColetado[] grupos = [.. coleta.GruposColetados.Where(static g => g.Codigo != Grupo), GrupoDeDependentes(daOutraFase)];
        ColetaDeclarada comOGrupoFora = new(ConfiguracaoPublicadaDeTeste.CamposDaColeta(coleta.Itens, grupos), grupos,
            [.. coleta.Formularios, daOutraFase], coleta.TermosExigidos, coleta.OpcoesDeclaradas, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
        return new(Configuracao.Cronograma, Configuracao.Avaliacao, Configuracao.Vagas,
            Configuracao.Exigencias, comOGrupoFora, Configuracao.DivulgacaoETaxa, Configuracao.IdentificadorLegivel);
    }

    private FormularioProcesso FormularioDaOutraFase()
    {
        FormularioProcesso daInscricao = Configuracao.Coleta.Formularios.Single(f => f.Codigo == Certidao.FormularioCodigo);
        Guid outraFase = Configuracao.Cronograma.CronogramaFases.Single(static f => !f.ColetaInscricao).Id;
        return FormularioProcesso.Criar(
            new FormularioDeclarado(CodigoDoFormulario.Criar("HABILITACAO").Value!, outraFase, daInscricao.Obrigatorio),
            CronogramaDoProcesso.Do(Configuracao.Cronograma.CronogramaFases), daInscricao.Titulo, daInscricao.Paginas,
            daInscricao.ModeloDeOrigem).Value!;
    }

    private static GrupoColetado GrupoDeDependentes(FormularioProcesso formulario)
    {
        DadoColetado campo = DadoColetadoDeTeste.Coletando("DADO_DEPENDENTE", 0).NoFormulario(formulario).Construir();
        return GrupoColetadoDeTeste.Agrupando(Grupo, 100).ComCampos(campo).Construir();
    }

    private static FormularioProcesso CopiarFormulario(FormularioProcesso formulario, ConfiguracaoPublicada configuracao) =>
        FormularioProcesso.Criar(
            new FormularioDeclarado(formulario.Codigo, formulario.FaseId, formulario.Obrigatorio),
            CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases), formulario.Titulo, formulario.Paginas,
            formulario.ModeloDeOrigem).Value!;

    public IUserContext Usuario(string contaId = "conta-1")
    {
        IUserContext contexto = Substitute.For<IUserContext>();
        contexto.Cpf.Returns(Dono.Valor);
        contexto.UserId.Returns(contaId);
        return contexto;
    }

    private ArquivoDoPedidoDeEnvio ArquivoDoPedido(TimeProvider relogio) =>
        new(Armazenamento, relogio, new DocumentoDoArquivoNovo(Documentos, Correcoes));

    public Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> Iniciar(
        DocumentoExigido exigencia, string? ocorrenciaId = null, Guid? apresentacaoId = null, DateTimeOffset? agora = null) =>
        IniciarEnvioDeDocumentoDaInscricaoCommandHandler.Handle(new IniciarEnvioDeDocumentoDaInscricaoCommand(ProcessoId, exigencia.Id, ocorrenciaId, apresentacaoId, "application/pdf", 2048),
            Acesso(relogio: new RelogioFixo(agora ?? DivulgacaoDeTeste.DentroDoPeriodo)),
            new InicioDoEnvioDeDocumento(new VersaoDaInscricaoResolver(Processos, Codecs),
                new ContextoDaVersaoFixadaResolver(Processos, Codecs), Inscricoes, Documentos, new RelogioFixo(agora ?? DivulgacaoDeTeste.DentroDoPeriodo), ResolverPermissao(), ArquivoDoPedido(new RelogioFixo(agora ?? DivulgacaoDeTeste.DentroDoPeriodo))),
            Correcoes, UnidadeDeTrabalho, CancellationToken.None);

    public Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarComo(IUserContext usuario) =>
        IniciarEnvioDeDocumentoDaInscricaoCommandHandler.Handle(new IniciarEnvioDeDocumentoDaInscricaoCommand(ProcessoId, Laudo.Id, null, null, "application/pdf", 2048),
            Acesso(usuario), new InicioDoEnvioDeDocumento(new VersaoDaInscricaoResolver(Processos, Codecs),
                new ContextoDaVersaoFixadaResolver(Processos, Codecs), Inscricoes, Documentos, DivulgacaoDeTeste.Relogio,
                ResolverPermissao(), ArquivoDoPedido(DivulgacaoDeTeste.Relogio)),
            Correcoes, UnidadeDeTrabalho, CancellationToken.None);

    /// <summary>O início do envio com a exigência e o tamanho do pedido tais como informados, inclusive ausentes.</summary>
    public Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarComCamposDoPedido(
        Guid? exigenciaId, long? tamanhoBytes, string tipoDeMidia = "application/pdf", string? ocorrenciaId = null, Guid? apresentacaoId = null) =>
        IniciarEnvioDeDocumentoDaInscricaoCommandHandler.Handle(new IniciarEnvioDeDocumentoDaInscricaoCommand(ProcessoId, exigenciaId, ocorrenciaId, apresentacaoId, tipoDeMidia, tamanhoBytes),
            Acesso(relogio: new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo)),
            new InicioDoEnvioDeDocumento(new VersaoDaInscricaoResolver(Processos, Codecs),
                new ContextoDaVersaoFixadaResolver(Processos, Codecs), Inscricoes, Documentos, new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo), ResolverPermissao(), ArquivoDoPedido(new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo))),
            Correcoes, UnidadeDeTrabalho, CancellationToken.None);

    public Task<(Result<ArquivoDaApresentacaoDto> Resposta, IEnumerable<object> Mensagens)> Confirmar(
        Guid arquivoId, IUserContext? usuario = null, string etag = "\"etag-do-put\"") =>
        ConfirmarEnvioDeDocumentoDaInscricaoCommandHandler.Handle(new ConfirmarEnvioDeDocumentoDaInscricaoCommand(ProcessoId, arquivoId, etag),
            Acesso(usuario), Confirmacao(), UnidadeDeTrabalho, CancellationToken.None);

    public AcessoAoDocumentoDaInscricao Acesso(IUserContext? usuario = null, TimeProvider? relogio = null)
    {
        IUserContext candidato = usuario ?? Usuario();
        return new(Consultas, Documentos, candidato,
            new PeriodoDaInscricaoResolver(Processos, Codecs, DivulgacaoDeTeste.Fuso()), relogio ?? DivulgacaoDeTeste.Relogio,
            new InscricaoDoDono(Consultas, candidato));
    }

    public ConfirmacaoDoEnvioDeDocumento Confirmacao() =>
        new(Inscricoes, Documentos, new DocumentosEnviadosDaInscricao(Documentos, Correcoes, ResolverPermissao()),
            Options.Create(new ReconciliacaoDaVerificacaoOptions()), DivulgacaoDeTeste.Relogio);

    public Task<Result> Remover(Guid arquivoId, IUserContext? usuario = null) =>
        RemoverArquivoDaInscricaoCommandHandler.Handle(new RemoverArquivoDaInscricaoCommand(ProcessoId, arquivoId), Acesso(usuario),
            new RemocaoDoArquivoDaInscricao(Inscricoes, Documentos, ArquivosAApagar, Correcoes, new DocumentosEnviadosDaInscricao(Documentos, Correcoes, ResolverPermissao()), DivulgacaoDeTeste.Relogio), UnidadeDeTrabalho, CancellationToken.None);

    public ArquivoDaApresentacao ArquivoPendente(Inscricao inscricao, TimeProvider? relogio = null)
    {
        ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(inscricao.Id, Guid.NewGuid(), Laudo, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(apresentacao.Id), inscricao.Id, Laudo, "application/pdf", 2048, relogio ?? DivulgacaoDeTeste.Relogio, PrazosDoArquivoEnviado.Envio).Value!;
        Documentos.ObterArquivoAsync(arquivo.Id, Arg.Any<CancellationToken>()).Returns(arquivo);
        Documentos.ObterApresentacaoAsync(apresentacao.Id, Arg.Any<CancellationToken>()).Returns(apresentacao);
        Documentos.ListarFormulariosDosPreenchimentosAsync(inscricao.Id, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [apresentacao.PreenchimentoId] = Laudo.FormularioCodigo.Valor });
        Documentos.ListarApresentacoesDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([apresentacao]);
        Documentos.ListarArquivosDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([arquivo]);
        return arquivo;
    }

    private static FaseCronograma Fase(int ordem, string codigo, bool coletaInscricao) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), codigo, OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: coletaInscricao, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            ordem, Inicio: new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 3, 20, 12, 0, 0, TimeSpan.Zero),
            UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar(codigo, PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private ConfiguracaoPublicada ConfiguracaoComDocumentos(ConfiguracaoPublicada conforme, FaseCronograma faseDaInscricao, FaseCronograma outraFase)
    {
        RegraDeComprovacao regraDeLaudo = RegraDeComprovacao.CriarRegraDeDocumento(Laudo, 0).Value!;
        RegraDeComprovacao regraDeCertidao = RegraDeComprovacao.CriarRegraDeDocumento(Certidao, 1, grupoDoFormularioParaRepeticao: Grupo).Value!;
        RegraDeComprovacao regraDeOutraFase = RegraDeComprovacao.CriarRegraDeDocumento(DeOutraFase, 2).Value!;
        GrupoColetado[] grupos = GruposDaInscricao(conforme);
        return new ConfiguracaoPublicada(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [faseDaInscricao, outraFase]),
            new AvaliacaoDeclarada(conforme.Avaliacao.Etapas, conforme.Avaliacao.CriteriosDesempate, conforme.Avaliacao.Classificacao),
            new VagasDeclaradas(conforme.Vagas.DistribuicaoVagas, new(1, false), conforme.Vagas.Fada is not null,
                conforme.Vagas.Fada, null, conforme.Vagas.AtendimentoEspecializado, null),
            new ExigenciasDeclaradas([Laudo, Certidao, DeOutraFase], [regraDeLaudo, regraDeCertidao, regraDeOutraFase]),
            new ColetaDeclarada(ConfiguracaoPublicadaDeTeste.CamposDaColeta(conforme.Coleta.Itens, grupos), grupos, conforme.Coleta.Formularios, [],
                [], [], null),
            new DivulgacaoETaxaDeclaradas(null, null), null);
    }

    private GrupoColetado[] GruposDaInscricao(ConfiguracaoPublicada conforme)
    {
        FormularioProcesso formulario = conforme.Coleta.Formularios.Single(f => f.Codigo == Certidao.FormularioCodigo);
        return [.. conforme.Coleta.GruposColetados, GrupoDeDependentes(formulario)];
    }

    private void ConfigurarRepositorios()
    {
        Correcoes.ObterDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => new CorrecoesDaInscricao(call.Arg<Guid>(), new Dictionary<string, Guid>(StringComparer.Ordinal), []));
        Documentos.ObterPreenchimentoAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());
        Armazenamento.GerarUrlUploadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns("https://armazenamento.exemplo/envio");
        Inscricoes.TentarAvancarRevisaoAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(true);
        Documentos.TentarReivindicarConfirmacaoAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(true);
    }
}
