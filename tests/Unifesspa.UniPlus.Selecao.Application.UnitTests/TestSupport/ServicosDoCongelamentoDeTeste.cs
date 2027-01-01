namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DublesDoCongelamentoDeTeste;

/// <summary>
/// As portas de que os serviços do congelamento dependem, com o que a suíte usa, e a construção de cada serviço
/// sobre elas no instante da chamada. O teste troca com <c>Com...</c> só a porta que quer descrever; o resto fica
/// como o handler real o receberia do contêiner.
/// </summary>
internal sealed class ServicosDoCongelamentoDeTeste
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static IEnderecoNoAcervoPublico EnderecoNoAcervo()
    {
        IEnderecoNoAcervoPublico endereco = Substitute.For<IEnderecoNoAcervoPublico>();
        endereco.De(Arg.Any<string>()).Returns(static chamada => new Uri($"https://acervo.teste/{chamada.Arg<string>()}"));
        return endereco;
    }

    /// <summary>A porta de escrita do registro central que confere e aceita o ato, sem reconhecer conflito algum na gravação.</summary>
    public static IRegistroDeAtoNormativo RegistroQueAceita()
    {
        IRegistroDeAtoNormativo registro = Substitute.For<IRegistroDeAtoNormativo>();
        registro.RegistrarAsync(Arg.Any<AtoNormativoPublicado>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        registro.TraduzirConflitoDaGravacao(Arg.Any<Exception>()).Returns((DomainError?)null);

        return registro;
    }

    public IProcessoSeletivoRepository Repositorio { get; private set; } = Substitute.For<IProcessoSeletivoRepository>();

    public IMotivoDeDecisaoDoProcessoRepository MotivosEscolhidos { get; } = MotivoDeTeste.SemEscolha();

    public IDocumentoAPublicarRepository Documentos { get; private set; } = Substitute.For<IDocumentoAPublicarRepository>();

    public IAtoDoProcessoRepository Atos { get; private set; } = Substitute.For<IAtoDoProcessoRepository>();

    public ICertameDivulgadoRepository Certames { get; } = Substitute.For<ICertameDivulgadoRepository>();

    public ISnapshotPublicacaoCanonicalizer Canonicalizer { get; private set; } = CanonicalizerSubstituto();

    public IUnitOfWork UnitOfWork { get; private set; } = Substitute.For<IUnitOfWork>();

    public IUserContext Usuario { get; private set; } = UsuarioAutenticado();

    public ITipoAtoPublicadoReader TiposDeAto { get; private set; } = TipoDeAtoReader();

    public IRegistroDeAtoNormativo Registro { get; private set; } = RegistroQueAceita();

    public IObrigatoriedadeLegalRepository ObrigatoriedadesLegais { get; private set; } = Substitute.For<IObrigatoriedadeLegalRepository>();

    public IModalidadeReader Modalidades { get; private set; } = CadastrosVivos.Modalidades();

    public ITipoDocumentoReader TiposDocumento { get; private set; } = CadastrosVivos.TiposDocumento();

    public IDadoCandidatoReader CatalogoDeDados { get; private set; } = CadastrosVivos.CatalogoDeDados();

    public ICalendarioVigenteReader Calendario { get; private set; } = CalendarioVigenteReaderDeTeste.ComVigente();

    public IResolvedorDaUnidadeResponsavel Unidades { get; private set; } = ResolvedorDeUnidadeDeTeste.ComAsUnidadesDeTeste();

    public IRegraCatalogoReader RegrasDeConsolidacao { get; private set; } = RegrasDeConsolidacaoDeTeste.Catalogo();

    public IPrecedenciaFaseReader Precedencias { get; private set; } = PrecedenciasDeTeste.SemArestas();

    public IRegistroCodecsEnvelope Codecs { get; private set; } = CodecsDeTeste.QueReidrataSemTiposDeAto();

    public TimeProvider Relogio { get; private set; } = new RelogioFixo(Agora);

    private ITipoEtapaReader TiposEtapa { get; } = CadastrosVivos.TiposEtapa();

    private ITipoDeficienciaReader TiposDeficiencia { get; } = CadastrosVivos.TiposDeficiencia();

    private IRegraCatalogoReader RegrasDesempate { get; } = CadastrosVivos.RegrasDesempate();

    private IResolvedorFusoInstitucional Fuso { get; } = new ResolvedorFusoDeTeste();

    private IResolvedorFusoInstitucional? FusoDaConferencia { get; set; }

    private IResolvedorFusoInstitucional? FusoDoInstante { get; set; }

    /// <summary>Os serviços de um processo que o repositório devolve para mutação, com o documento do edital confirmado.</summary>
    public static ServicosDoCongelamentoDeTeste Para(ProcessoSeletivo processo) =>
        new ServicosDoCongelamentoDeTeste().ComProcesso(processo);

    public ServicosDoCongelamentoDeTeste ComProcesso(ProcessoSeletivo processo)
    {
        Repositorio = RepositorioDoProcesso(processo);
        Documentos = RepositorioDeDocumento(processo.Id);

        return ComMotivosDeDecisaoDoProcesso(processo);
    }

    // O processo escolhe, no rascunho, os motivos das decisões que declara; a porta devolve essa escolha, inclusive depois da publicação.
    public ServicosDoCongelamentoDeTeste ComMotivosDeDecisaoDoProcesso(ProcessoSeletivo processo)
    {
        _ = MotivosDeDecisaoDoProcessoDeTeste.Escolha(processo);
        MotivosEscolhidos.ListarEscolhaAtualComOrigemAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => MotivosDeDecisaoDoProcessoDeTeste.Escolha(processo));
        MotivosEscolhidos.ListarEscolhaAtualAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => [.. MotivosDeDecisaoDoProcessoDeTeste.Escolha(processo).Select(static m => m.Escolhido)]);

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComRepositorio(IProcessoSeletivoRepository repositorio)
    {
        Repositorio = repositorio;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComDocumentos(IDocumentoAPublicarRepository documentos)
    {
        Documentos = documentos;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComAtos(IAtoDoProcessoRepository atos)
    {
        Atos = atos;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComCanonicalizer(ISnapshotPublicacaoCanonicalizer canonicalizer)
    {
        Canonicalizer = canonicalizer;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComUnitOfWork(IUnitOfWork unitOfWork)
    {
        UnitOfWork = unitOfWork;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComUsuario(IUserContext usuario)
    {
        Usuario = usuario;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComTiposDeAto(ITipoAtoPublicadoReader tiposDeAto)
    {
        TiposDeAto = tiposDeAto;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComRegistroDeAtos(IRegistroDeAtoNormativo registro)
    {
        Registro = registro;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComObrigatoriedadesLegais(IObrigatoriedadeLegalRepository obrigatoriedadesLegais)
    {
        ObrigatoriedadesLegais = obrigatoriedadesLegais;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComModalidades(IModalidadeReader modalidades)
    {
        Modalidades = modalidades;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComTiposDocumento(ITipoDocumentoReader tiposDocumento)
    {
        TiposDocumento = tiposDocumento;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComCatalogoDeDados(IDadoCandidatoReader catalogoDeDados)
    {
        CatalogoDeDados = catalogoDeDados;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComCalendario(ICalendarioVigenteReader calendario)
    {
        Calendario = calendario;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComUnidades(IResolvedorDaUnidadeResponsavel unidades)
    {
        Unidades = unidades;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComRegrasDeConsolidacao(IRegraCatalogoReader regras)
    {
        RegrasDeConsolidacao = regras;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComPrecedencias(IPrecedenciaFaseReader precedencias)
    {
        Precedencias = precedencias;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComCodecs(IRegistroCodecsEnvelope codecs)
    {
        Codecs = codecs;

        return this;
    }

    /// <summary>A versão vigente que o repositório devolve ao processo, para a retificação.</summary>
    public ServicosDoCongelamentoDeTeste ComVersaoVigente(ProcessoSeletivo processo, VersaoConfiguracao versaoVigente)
    {
        ArgumentNullException.ThrowIfNull(processo);
        Certames.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(CertameDivulgadoDeTeste.DaVersao(versaoVigente));
        Repositorio.ObterVersaoAtualAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(versaoVigente);

        return this;
    }

    /// <summary>O fuso que só a conferência da configuração resolve; o instante da publicação segue lido no fuso do ambiente.</summary>
    public ServicosDoCongelamentoDeTeste ComFusoDaConferencia(IResolvedorFusoInstitucional fuso)
    {
        FusoDaConferencia = fuso;

        return this;
    }

    /// <summary>O fuso que o instante único da operação lê, antes de qualquer consulta.</summary>
    public ServicosDoCongelamentoDeTeste ComFusoDoInstante(IResolvedorFusoInstitucional fuso)
    {
        FusoDoInstante = fuso;

        return this;
    }

    public ServicosDoCongelamentoDeTeste ComRelogio(TimeProvider relogio)
    {
        Relogio = relogio;

        return this;
    }

    internal LeituraDoPedidoDaRetificacao LeituraDoPedido(IEsquemaDoDocumentoDaConfiguracao esquema) =>
        new(new LeituraDoDocumentoDaConfiguracao(esquema), AtoEDocumento(), Repositorio, LeituraDoInstante());

    public LeituraDoInstanteDoComando LeituraDoInstante() => new(Relogio, FusoDoInstante ?? Fuso);

    public ConferenciaDoAtoEDoDocumento AtoEDocumento() => new(Documentos, Repositorio, Atos, new ConferenciaDoTipoDeAto(TiposDeAto), Anexos(), LeituraDoInstante());

    public LeituraDaBaseDaRetificacao LeituraDaBase() => new(Repositorio, Codecs);

    public LeituraDasVersoesPublicadas VersoesPublicadas() => new(Repositorio, Codecs);

    public IModeloDeDocumentoAtivoReader ModelosAtivos { get; } = CadastrosVivos.ModelosAtivos();

    public ConferenciaDoCatalogoEDaProtecao Catalogos() => new(CatalogoDeDados, TiposDocumento, Substitute.For<ITipoFaseReader>(), CadastrosVivos.Modalidades(), ModelosAtivos);

    public RecopiaAoCongelar Recopia() => new(Unidades, VersoesPublicadas(), Modalidades);

    public ResolucaoDosTiposDeAtoUnicos TiposDeAtoUnicos() => new(TiposDeAto, Atos);

    public ConferenciaDosAnexosDoEdital Anexos() => new(Documentos);

    public ConferenciaDeConformidadeLegal ConformidadeLegal() =>
        new(ObrigatoriedadesLegais, Modalidades, TiposDocumento, TiposEtapa, TiposDeficiencia, RegrasDesempate);

    public LeituraDosCadastrosDaConfiguracao CadastrosDaConfiguracao() => new(TiposDeAtoUnicos(), Contextos(), Corretores(), new LeituraDasPrecedenciasDosCadastros(Precedencias), MotivosEscolhidos, Microsoft.Extensions.Options.Options.Create(new ProvaPresencialOptions { LimiteDeMunicipios = LimiteDeMunicipios }), Assinantes());

    public IAssinanteReader CadastroDeAssinantes { get; } = Substitute.For<IAssinanteReader>();

    public LeituraDosAssinantesDaConfiguracao Assinantes() => new(CadastroDeAssinantes, Substitute.For<Unifesspa.UniPlus.Governance.Contracts.IUnidadeReader>());

    /// <summary>A leitura de assinantes da análise, com acesso permitido e cadastro vazio, para os cenários que não descrevem assinantes.</summary>
    public AssinantesDasFasesNaAnalise AssinantesDasFasesNaAnalise()
    {
        CadastroDeAssinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<AssinanteView>());
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(new DecisaoPermitida(null!, null!, null!));
        return new(Assinantes(), Substitute.For<Unifesspa.UniPlus.Governance.Contracts.IUnidadeReader>(),
            new RegistroDaLeituraDosAssinantes(verificador));
    }

    public LeituraDoContextoDeContagemDePrazos Contextos() => new(Calendario, Fuso);

    public LeituraDasRegrasCitadasNaConfiguracao Corretores() => new(RegrasDeConsolidacao);

    public ConferenciaDosDocumentosDaOperacao DocumentosDaOperacao() => new(Anexos(), ConformidadeLegal());

    public IFasesIniciadasDoProcesso LeitorDeFasesIniciadas { get; } = FasesIniciadasSemNenhuma();

    public IEncerramentoDoPrazoRepository EncerramentosDePrazo { get; } = Substitute.For<IEncerramentoDoPrazoRepository>();

    public IConsultaDaComposicaoDasBancas ComposicaoDasBancas { get; } = Substitute.For<IConsultaDaComposicaoDasBancas>();

    public IAtosPraticadosPelasBancas AtosDasBancas { get; } = AtosDasBancasSemNenhum();

    public LeituraDosDadosDaExecucao DadosDaExecucao() => new(LeitorDeFasesIniciadas, Atos, Certames,
        new PrazosAEncerrarDoProcesso(new PrazoDoFormularioResolver(Repositorio, Codecs), EncerramentosDePrazo), Fuso, ComposicaoDasBancas, AtosDasBancas);

    private static IAtosPraticadosPelasBancas AtosDasBancasSemNenhum()
    {
        IAtosPraticadosPelasBancas atos = Substitute.For<IAtosPraticadosPelasBancas>();
        atos.LerAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao.AtosDasBancas.Nenhum);
        return atos;
    }

    /// <summary>As portarias do processo, que aqui não tem nenhuma.</summary>
    public PortariasNaRetificacao Portarias()
    {
        IPortariaDeDesignacaoRepository portarias = Substitute.For<IPortariaDeDesignacaoRepository>();
        AcessoAsPortarias acesso = new(Substitute.For<IVerificadorDeAcesso>(), Substitute.For<IUnidadeDasBancasNaVersaoVigente>(),
            new ConfiguracaoVigenteDoProcesso(Repositorio, Codecs), portarias, TimeProvider.System);
        return new(portarias, acesso, Codecs);
    }

    public ConferenciaDaOperacaoAoCongelar Operacao() => new(DocumentosDaOperacao(), new ConferenciaDasCondicoesDaRetificacao(DadosDaExecucao(), Comparacao, Portarias()));

    private static IFasesIniciadasDoProcesso FasesIniciadasSemNenhuma()
    {
        IFasesIniciadasDoProcesso fases = Substitute.For<IFasesIniciadasDoProcesso>();
        fases.ObterInicioAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(new InicioDasFases([], new DadosDoInicioDasFases([], [], [], [], [], [])));
        fases.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(FasesIniciadas.Nenhuma);

        return fases;
    }

    public ConferenciaDaConfiguracaoAoCongelar Conferencia() =>
        new(Catalogos(), Recopia(), MunicipiosNoGeo(), FusoDaConferencia ?? Fuso, CadastrosDaConfiguracao(), Operacao());

    public IConferenciaEnderecoGeo Geo { get; } = Substitute.For<IConferenciaEnderecoGeo>();

    public int LimiteDeMunicipios { get; set; } = 100;

    public ConferenciaDosMunicipiosNoGeo MunicipiosNoGeo() => new(Geo);

    public MontagemDoCongelamento Montagem() => new(Canonicalizer, Usuario);

    public MontagemDaDivulgacao Divulgacao() => new(Certames, EnderecoNoAcervo());

    public GravacaoDaVersaoCongelada Gravacao() => new(Repositorio, Atos, Registro, Divulgacao(), UnitOfWork, Portarias());

    public CongelamentoDaVersao Congelamento() => new(AtoEDocumento(), Conferencia(), Montagem(), Gravacao(), Aplicacao(), UnitOfWork, MotivosEscolhidos);

    public IProcessoSeletivoRepository RepositorioDasExigencias { get; } = Substitute.For<IProcessoSeletivoRepository>();

    internal ComparacaoComAVersaoBase Comparacao { get; set; } = new(Substitute.For<IProjecaoDaVersaoPublicada>(), EsquemaVazio());

    public CenarioDoRascunho CadastrosDaRetificacao { get; } = CadastrosParaRetificacao();

    private static CenarioDoRascunho CadastrosParaRetificacao()
    {
        CenarioDoRascunho cadastros = new();
        CadastrosDasVagasDoRascunhoDeTeste.CadastrarModalidades(cadastros, [CadastrosVivos.Modalidade("AC")]);
        cadastros.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(CatalogoDoConjuntoBasico.Com(CadastrosVivos.DadosDeModalidade()));
        return cadastros;
    }

    internal static ServicosDoCongelamentoDeTeste ComProjecaoVazia() => new()
    {
        Comparacao = new ComparacaoComAVersaoBase(ProjecaoVaziaDeTeste.Criar(), EsquemaVazio()),
    };

    internal AplicacaoDoDocumentoDaRetificacao Aplicacao()
    {
        RepositorioDasExigencias.ObterVersoesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(chamada => Repositorio.ObterVersoesAsync(chamada.Arg<Guid>(), chamada.Arg<CancellationToken>()));
        return new(new LeituraDasExigenciasDaRetificacao(CadastrosDaRetificacao.CadastrosCitados), new LeituraDasInclusoesDaRetificacao(CadastrosDaRetificacao.CadastrosCitados), new ReinclusoesDaRetificacao(new ExigenciasEFormulariosJaPublicados(RepositorioDasExigencias, Codecs), Comparacao), Comparacao);
    }

    public Task<(Result Resposta, IEnumerable<object> Eventos)> PublicarAsync(PublicarProcessoSeletivoCommand comando) =>
        PublicarProcessoSeletivoCommandHandler.Handle(comando, Repositorio, Congelamento(), CancellationToken.None);

    /// <summary>
    /// O esquema do documento sem nenhum ponto declarado e a projeção da versão base vazia: a retificação de teste não traz
    /// diferença nem período, e as conferências que a comparam com a base não têm o que apontar.
    /// </summary>
    public static IEsquemaDoDocumentoDaConfiguracao EsquemaVazio()
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(new FormaDoNo([], [], somenteLeitura: false, parte: null, () => new Dictionary<string, FormaDoNo>(), () => null));
        esquema.Avaliar(Arg.Any<System.Text.Json.Nodes.JsonObject>()).Returns([]);

        return esquema;
    }

    public Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(RetificarProcessoSeletivoCommand comando) =>
        RetificarAsync(comando, EsquemaVazio(), new System.Text.Json.Nodes.JsonObject());

    /// <summary>Retifica com o esquema do documento e a projeção da versão base que o cenário informa.</summary>
    public async Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(
        RetificarProcessoSeletivoCommand comando, IEsquemaDoDocumentoDaConfiguracao esquema, System.Text.Json.Nodes.JsonObject documentoDaBase)
    {
        (Result<string> resposta, IEnumerable<object> eventos) = await RetificarAsync(comando, esquema, documentoDaBase,
            Substitute.For<IComposicaoDaBancaRepository>()).ConfigureAwait(false);
        return (resposta.IsSuccess ? Result.Success() : Result.ValidationFailure(resposta.Errors), eventos);
    }

    public async Task<(Result<string> Resposta, IEnumerable<object> Eventos)> RetificarAsync(
        RetificarProcessoSeletivoCommand comando, IEsquemaDoDocumentoDaConfiguracao esquema,
        System.Text.Json.Nodes.JsonObject documentoDaBase, IComposicaoDaBancaRepository composicao)
    {
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<System.Text.Json.Nodes.JsonObject>.Success(documentoDaBase));
        Comparacao = new(projecao, esquema);
        return await RetificarProcessoSeletivoCommandHandler.Handle(comando,
            new(Repositorio, Congelamento(), LeituraDaBase(), LeituraDoPedido(esquema), Comparacao, composicao), CancellationToken.None).ConfigureAwait(false);
    }

    public Task<(Result Resposta, IEnumerable<object> Eventos)> PublicarAsync(Guid processoId) =>
        PublicarAsync(new PublicarProcessoSeletivoCommand(
            processoId, "001/2026", null, null, DocumentoEditalId: Guid.CreateVersion7(), Ato: PublicacaoDeTeste.NovoAto()));

    public Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(Guid processoId) =>
        RetificarAsync(new RetificarProcessoSeletivoCommand(
            processoId, PrecondicaoIfMatch.Curinga, ConfiguracaoDeTeste.SemMudancas, "Correção do prazo",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto()));

    public AvaliacaoDaConformidade Avaliacao() => new(
        new LeituraDaVersaoPublicadaDoPainel(Repositorio, Codecs, new LeituraDasVersoesPublicadas(Repositorio, Codecs), DadosDaExecucao()),
        new LeituraDosCadastrosDoPainel(
            Contextos(), Corretores(), new LeituraDosTiposDeAtoUnicosDoPainel(Repositorio, TiposDeAtoUnicos(), Relogio),
            new LeituraDasPrecedenciasDosCadastros(Precedencias), MunicipiosNoGeo(), Assinantes()),
        MotivosEscolhidos, Catalogos(), Microsoft.Extensions.Options.Options.Create(new ProvaPresencialOptions { LimiteDeMunicipios = LimiteDeMunicipios }),
        Recopia(), Relogio);

    public Task<Result<ConformidadeProcessoSeletivoDto>> ConformidadeAsync(ObterConformidadeProcessoSeletivoQuery consulta) =>
        ObterConformidadeProcessoSeletivoQueryHandler.Handle(consulta, Repositorio, Avaliacao(), CancellationToken.None);
}
