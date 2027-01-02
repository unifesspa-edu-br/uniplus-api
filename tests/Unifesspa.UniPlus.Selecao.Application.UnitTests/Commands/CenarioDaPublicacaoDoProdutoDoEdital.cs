namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CenarioDaPublicacaoDoProdutoDoEdital
{
    public CenarioDaPublicacaoDoProdutoDoEdital()
    {
        Principal = Documento(FaseDoItem.FaseId);
        Processos.ObterSiglaDaUnidadeAdministradoraAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns("CEPS");
        Processos.ObterAtosCriadoresAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([VersaoDivulgadaAtoId]);
        ConfigurarCertameDivulgado();
        Atos.ObterComAnexosAsync(VersaoDivulgadaAtoId, Arg.Any<CancellationToken>()).Returns(RegistroDoAto(VersaoDivulgadaAtoId, "EDITAL_ABERTURA"));
        Atos.ListarDoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => AtosDoProcesso.ToList());
        ConfigurarDocumentos();
        Codecs.LeAVersao(Versao).Returns(true);
        Usuario.UserId.Returns(ContaId);
        Fases.DoItemPrevistoAsync(ProcessoId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => ItensDoCronograma.ContainsKey(call.ArgAt<Guid>(1)) ? FaseDoItem : null);
        Verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        Tipo(Materia, resultado: true);
        Recursos = new(this);
    }

    /// <summary>Os prazos de recurso, as versões de cada data e a lista dos itens do mesmo processo.</summary>
    internal CenarioDosRecursosContraOsItens Recursos { get; }

    private void ConfigurarDocumentos()
    {
        Atos.ListarDocumentosJaUsadosAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid>());
        NoProcesso(Principal);
    }

    /// <summary>Os documentos que o processo tem, no lugar dos anteriores; devolve o primeiro.</summary>
    public DocumentoAPublicar NoProcesso(params DocumentoAPublicar[] documentos)
    {
        ArgumentNullException.ThrowIfNull(documentos);
        Documentos.ListarDoProcessoAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => documentos.Where(d => call.ArgAt<IReadOnlyCollection<Guid>>(1).Contains(d.Id)).ToList());
        return documentos[0];
    }

    /// <summary>O acesso de quem publica à publicação do processo na unidade dona, que não é a da fase.</summary>
    public void NaDona(ResultadoDoAcesso acesso)
    {
        Donos.DoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(UnidadesDeTeste.Cga.OrigemId);
        Verificador.ExigirAsync(PermissaoSelecao.ProcessosPublicar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(acesso);
    }

    private void ConfigurarCertameDivulgado()
    {
        _divulgado = CertameDivulgado.Criar(ProcessoId, new(1, VersaoDivulgadaAtoId, new string('a', 64), "1", """{"nome":"documento"}""", Agora), new FacetasDoCertameDivulgado("psm-medicina-2027", "PSM Medicina 2027", "001/2027", [], Agora.AddDays(-1), Agora.AddDays(20)));
        Divulgados.ObterParaMutacaoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_divulgado);
    }

    public const string Materia = "RESULTADO_HOMOLOGACAO";
    public const string Versao = "0.0.10";
    public const string ContaId = "conta-do-administrador";
    public static readonly DateTimeOffset Agora = new(2027, 1, 20, 12, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly DataDoAto = new(2027, 1, 20);
    public static readonly Guid ProcessoDosDocumentos = Guid.CreateVersion7();

    private CertameDivulgado _divulgado = null!;

    public CertameDivulgado Divulgacao => _divulgado;

    public Guid ProcessoId { get; } = Guid.CreateVersion7();
    public Guid VersaoDivulgadaAtoId { get; } = Guid.CreateVersion7();
    public UnidadeDaFase FaseDoItem { get; } = new(Guid.CreateVersion7(), UnidadesDeTeste.Ceps.OrigemId);

    public IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    public ICertameDivulgadoRepository Divulgados { get; } = Substitute.For<ICertameDivulgadoRepository>();
    public IAtoDoProcessoRepository Atos { get; } = Substitute.For<IAtoDoProcessoRepository>();
    public IPrazoDeRecursoRepository Prazos { get; } = Substitute.For<IPrazoDeRecursoRepository>();
    public IResultadosDasAvaliacoesRepository Resultados { get; } = Substitute.For<IResultadosDasAvaliacoesRepository>();
    public IDocumentoAPublicarRepository Documentos { get; } = Substitute.For<IDocumentoAPublicarRepository>();
    public IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();
    public ITipoAtoPublicadoReader Tipos { get; } = Substitute.For<ITipoAtoPublicadoReader>();
    public IRegistroDeAtoNormativo Registro { get; } = ServicosDoCongelamentoDeTeste.RegistroQueAceita();
    public IUserContext Usuario { get; } = Substitute.For<IUserContext>();
    public IUnidadeDaFaseNaVersaoVigente Fases { get; } = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
    public IUnidadeDonaDoProcesso Donos { get; } = Substitute.For<IUnidadeDonaDoProcesso>();
    public IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
    public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();
    public IPublicacoesDoCalculoRepository PublicacoesDoCalculo { get; } = Substitute.For<IPublicacoesDoCalculoRepository>();
    public IJulgamentosDoDefinitivoRepository JulgamentosDoDefinitivo { get; } = Substitute.For<IJulgamentosDoDefinitivoRepository>();

    public IDocumentosDoResultadoRepository DocumentosDoResultado { get; } = Substitute.For<IDocumentosDoResultadoRepository>();

    /// <summary>O último cálculo da classificação; sem configurar, não há nenhum.</summary>
    public ILeitorDoUltimoCalculoDaClassificacao UltimosCalculos { get; } = Substitute.For<ILeitorDoUltimoCalculoDaClassificacao>();

    // O que a versão publicada congelou do tipo do item; o catálogo vivo (Tipos) só diz que o tipo existe.
    public TipoDeAtoCongelado Congelado { get; set; } = new(Materia, Nome: "Nome do ato", UnicoPorObjeto: false, EhResultado: true, CongelaConfiguracao: false);

    // O que a versão publicada declara para contar prazo de recurso; só o cenário com recurso preenche.
    public ReferenciaRegra? Convencao { get; set; }
    public CalendarioDiasUteisCongelado? Calendario { get; set; }

    /// <summary>O documento do pedido, enviado para a fase do item.</summary>
    public DocumentoAPublicar Principal { get; }
    public List<AtoDoProcesso> AtosDoProcesso { get; } = [];
    public List<EtapaProcesso> EtapasComItens { get; } = [];
    public Dictionary<Guid, IdentidadeDoItemDoEdital> ItensDoCronograma { get; private set; } = [];

    public async Task DeveRecusar(PublicarProdutoDoEditalCommand comando, string codigoEsperado)
    {
        Atos.ClearReceivedCalls();
        UnitOfWork.ClearReceivedCalls();

        (Result<AtoPublicadoDto> resposta, IEnumerable<object> mensagens) = await Publicar(comando);

        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Should().ContainSingle();
        resposta.Error!.Code.Should().Be(codigoEsperado);
        mensagens.Should().BeEmpty("a recusa acontece antes de qualquer envio ao registro central");
        await Atos.DidNotReceive().AdicionarAsync(Arg.Any<AtoDoProcesso>(), Arg.Any<CancellationToken>());
        await UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>Publica e devolve todas as causas da recusa, conferindo que nada foi gravado nem enviado à porta.</summary>
    public async Task<IReadOnlyList<FieldError>> Recusas(PublicarProdutoDoEditalCommand comando)
    {
        (Result<AtoPublicadoDto> resposta, IEnumerable<object> mensagens) = await Publicar(comando);

        resposta.IsFailure.Should().BeTrue();
        mensagens.Should().BeEmpty("a recusa acontece antes de qualquer envio ao registro central");
        await Atos.DidNotReceive().AdicionarAsync(Arg.Any<AtoDoProcesso>(), Arg.Any<CancellationToken>());
        await Registro.DidNotReceive().RegistrarAsync(Arg.Any<AtoNormativoPublicado>(), Arg.Any<CancellationToken>());
        await UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        return resposta.Errors;
    }

    public Task<(Result<AtoPublicadoDto> Resposta, IEnumerable<object> Eventos)> Publicar(
        PublicarProdutoDoEditalCommand comando, TimeProvider? relogio = null, IResolvedorFusoInstitucional? fuso = null) =>
        PublicarProdutoDoEditalCommandHandler.Handle(
            comando, Processos, new AcessoAPublicacaoDaFase(Verificador, Fases),
            Preparacao(relogio, fuso), Publicacao(), CancellationToken.None);

    internal PreparacaoDaPublicacaoDoProdutoDoEdital Preparacao(TimeProvider? relogio = null, IResolvedorFusoInstitucional? fuso = null) =>
        new(Pedidos(relogio, fuso),
            Conferencia(),
            new ConferenciaDoCalculoNaPublicacao(new(UltimosCalculos, comparacao: null!, pareceres: null!, alcance: null!)),
            new ConferenciaDosRecursosAntesDoDefinitivo(Recursos.RecursoDosItens()),
            PublicacoesDoCalculo,
            new ConferenciaDaListaDoResultado(DocumentosDoResultado, new ConferenciaDoDocumentoNaPublicacao(null!, Documentos), new(Documentos)),
            new JulgamentosDosRecursosDosPreliminares(Prazos, JulgamentosDoDefinitivo));

    internal PublicacaoDoAtoDoProcesso Publicacao() => new(Atos, Prazos, PublicacoesDoCalculo, Resultados,
        JulgamentosDoDefinitivo, Registro, UnitOfWork);

    private ConferenciaDoPedidoDoAto Pedidos(TimeProvider? relogio, IResolvedorFusoInstitucional? fuso) =>
        new(new ConferenciaDoProcessoDivulgado(Processos, Divulgados),
            new LeituraDoInstanteDoComando(relogio ?? new RelogioFixo(Agora), fuso ?? new ResolvedorFusoDeTeste()),
            new ConferenciaDosDocumentosDoAto(Documentos, Atos, new DocumentosUtilizaveisNoAto(Verificador, Donos)));

    private ConferenciaDoTipoDoItem TiposDoItem() => new(new ConferenciaDoTipoDeAto(Tipos));

    /// <summary>A porta por que o Ingresso confere e registra o ato de convocação de uma chamada.</summary>
    public IAtoDaChamada AtoDaChamada(IResolvedorFusoInstitucional? fuso = null) =>
        new AtoDaChamada(
            Pedidos(null, fuso), new ConferenciaDoItemDaConvocacao(new ConfiguracaoVigenteDoProcesso(Processos, Codecs), TiposDoItem()),
            Publicacao());

    public ConferenciaDoProdutoDoEdital Conferencia() =>
        new(new ConfiguracaoVigenteDoProcesso(Processos, Codecs), TiposDoItem(),
            new LeituraDosCiclosDosItens(Atos, new DeclaracoesDeCicloNovoDasVersoes(Processos, Codecs)), new ConferenciaDoAtoCorrigido(Atos, Processos), new CalculoDoPrazoDeRecurso(new ResolvedorFusoDeTeste()), Usuario);

    public PublicarProdutoDoEditalCommand Comando(Guid produtoId, bool politica = true, Guid? corrige = null) =>
        new(ProcessoId, produtoId, "5/2027", DataDoAto, "Diretor do CEPS", Principal.Id,
            PoliticaDeDivulgacaoConfirmada: politica, AtoCorrigidoId: corrige, MotivoDaCorrecao: corrige is null ? null : "Erro de digitação");

    /// <summary>O tipo no catálogo vivo, que a publicação só consulta para saber que ele existe e vigora.</summary>
    public void Tipo(string codigo, bool resultado, bool unico = false, bool congela = false) =>
        Tipos.ObterVigenteAsync(codigo, DataDoAto, Arg.Any<CancellationToken>())
            .Returns(new TipoAtoPublicadoView(codigo, "Resultado da homologação", CongelaConfiguracao: congela, UnicoPorObjeto: unico, EfeitoIrreversivel: false, EhResultado: resultado));

    public void Cronograma(params FaseCronograma[] fases)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2027 — Medicina");
        ItensDoCronograma = IdentidadeDoItemDoEdital.Dos(fases, [.. processo.Etapas, .. EtapasComItens]);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            ProcessoId, new DocumentoCongelado([1], Versao, "canonical-json/sha256@v1", new string('a', 64)),
            Guid.CreateVersion7(), "sub", Agora);
        Processos.ObterVersaoVigenteAsync(ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        Codecs.Reidratar(versao).Returns(_ => Result<EnvelopeReidratado>.Success(Envelope(processo, fases)));
    }

    internal EnvelopeReidratado Envelope(ProcessoSeletivo processo, IReadOnlyList<FaseCronograma> fases) =>
        new(new ConfiguracaoPublicada(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, Convencao, fases),
            new AvaliacaoDeclarada([.. processo.Etapas, .. EtapasComItens], [.. processo.CriteriosDesempate], processo.Classificacao!),
            new VagasDeclaradas([.. processo.DistribuicaoVagas], new(1, false), processo.Fada is not null,
                processo.Fada, null, processo.AtendimentoEspecializado!, null),
            new ExigenciasDeclaradas([.. processo.DocumentosExigidos], []),
            new ColetaDeclarada([], [], [], [],
                [], [], null),
            new DivulgacaoETaxaDeclaradas(null, null), null),
            DadosEdital.Criar("001/2027", Agora, Agora.AddDays(30), Guid.CreateVersion7()).Value!,
            new string('a', 64), "America/Sao_Paulo", retificacao: null, conformidade: null, dadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada(CalendarioDiasUteis: Calendario, TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado>(StringComparer.Ordinal) { [Materia] = Congelado }));

    public static FaseCronograma Fase(string codigo, int ordem, params ProdutoDaFase[] produtos) =>
        Fase(codigo, ordem, UnidadesDeTeste.Ceps, produtos);

    public static FaseCronograma Fase(string codigo, int ordem, UnidadeResponsavelSnapshot unidade, params ProdutoDaFase[] produtos) =>
        CriarFase(Guid.CreateVersion7(), codigo, ordem, unidade, new PublicacoesDaFase(produtos, RegraRecurso: null));

    internal static FaseCronograma FaseDaOrigem(Guid origem, string codigo, int ordem, RegraRecursoFase? recurso, params ProdutoDaFase[] produtos) =>
        CriarFase(origem, codigo, ordem, UnidadesDeTeste.Ceps, new PublicacoesDaFase(produtos, recurso));

    /// <summary>A fase que decide a classificação e divulga os itens dados.</summary>
    internal static FaseCronograma FaseDaClassificacao(RegraRecursoFase? recurso, params ProdutoDaFase[] produtos) =>
        CriarFase(Guid.CreateVersion7(), "RESULTADO", 1, UnidadesDeTeste.Ceps, new PublicacoesDaFase(produtos, recurso, ["CLASSIFICACAO"], null));

    private static FaseCronograma CriarFase(
        Guid origem, string codigo, int ordem, UnidadeResponsavelSnapshot unidade, PublicacoesDaFase publicacoes) =>
        FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(
                origem, codigo, OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(ordem, Inicio: Agora, Fim: Agora.AddDays(10), unidade),
            publicacoes,
            bancasRequeridas: []).Value!;

    public static (ProdutoDaFase Preliminar, ProdutoDaFase Definitivo) Par() =>
        (ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar), ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Definitivo));

    public (ProdutoDaFase Preliminar, ProdutoDaFase Definitivo) ParNaMesmaFase()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        Cronograma(Fase("HOMOLOGACAO_INSCRICOES", 1, preliminar, definitivo));
        return (preliminar, definitivo);
    }

    /// <summary>O preliminar com recurso de dois dias úteis, contados do dia seguinte, com calendário completo até a data informada.</summary>
    public (ProdutoDaFase Preliminar, ProdutoDaFase Definitivo) ParComRecurso(DateOnly fimDaCobertura, string codigoDaFase = CenarioDosRecursosContraOsItens.CodigoDaHomologacao)
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        Convencao = ReferenciaRegra.De(ConvencaoDeContagemDoPrazo.ExcluiDiaInicial.Codigo(), "v1", new string('c', 64));
        Calendario = CalendarioDiasUteisCongelado.Criar(
            Guid.CreateVersion7(), "1", CoberturaDoCalendarioCongelada.Criar(new DateOnly(2027, 1, 1), fimDaCobertura).Value!,
            [DiaNaoUtilCongelado.Criar(new DateOnly(2027, 1, 1), "NACIONAL", null, null, null).Value!]).Value!;
        Cronograma(Recursos.FaseComRecurso(preliminar, definitivo, codigoDaFase));
        return (preliminar, definitivo);
    }

    /// <summary>Um ato já publicado do item, registrado na Seleção e conhecido como ato do processo.</summary>
    public AtoDoProcesso Publicado(string tipo, Guid produtoId, int ciclo = PublicacaoDoItemDoEdital.PrimeiroCiclo, AtoDoProcesso? substitui = null)
    {
        AtoDoProcesso ato = AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), ProcessoId, tipo, tipo, "1/2027", DataDoAto, "Diretor do CEPS", "ceps", "psm-medicina-2027",
                Principal.Id, [], PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(ItensDoCronograma[produtoId], ciclo, substitui?.Id)),
            Agora.AddMinutes(-60 + AtosDoProcesso.Count)).Value!;
        _divulgado.AbrirEntradaDoAto(CertameDivulgadoDeTeste.Ato(ato.Id, null));
        AtosDoProcesso.Add(ato);
        Atos.ObterProcessoDoAtoAsync(ato.Id, Arg.Any<CancellationToken>()).Returns(ProcessoId);
        Atos.ListarCadeiaDeCorrecaoAsync(ato.Id, Arg.Any<CancellationToken>()).Returns([ato.Id]);
        return ato;
    }

    private AtoDoProcesso RegistroDoAto(Guid atoId, string tipo) => AtoDoProcesso.Registrar(
        new NovoAtoDoProcesso(
            atoId, ProcessoId, tipo, tipo, "1/2027", DataDoAto, "Diretor do CEPS", "ceps", "psm-medicina-2027",
            Guid.CreateVersion7(), []),
        Agora).Value!;

    /// <summary>Um documento confirmado: enviado para a fase informada ou, sem ela, pela unidade dona do processo.</summary>
    public static DocumentoAPublicar Documento(Guid? faseId, string tipoDeMidia = TiposDeMidiaDeArquivo.Pdf)
    {
        RelogioFixo relogio = new(Agora);
        DocumentoAPublicar documento = (faseId is { } fase
            ? DocumentoAPublicar.IniciarPendenteDaFase(ProcessoDosDocumentos, fase, "lista", tipoDeMidia, relogio, TimeSpan.FromMinutes(15))
            : DocumentoAPublicar.IniciarPendente(ProcessoDosDocumentos, FinalidadeDoDocumento.DocumentoDeAto, "lista", tipoDeMidia, relogio, TimeSpan.FromMinutes(15))).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(2048, new string('c', 64), new RelogioFixo(Agora)).IsSuccess.Should().BeTrue();
        return documento;
    }
}
