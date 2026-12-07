namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A consulta dos itens que o edital vigente declara publicar cruza o cronograma congelado com o
/// registro dos atos do processo e diz, de cada item, a situação e se ele pode sair agora.
/// </summary>
public sealed class ListarProdutosPrevistosDoProcessoQueryHandlerTests
{
    private const string Materia = "RESULTADO_HOMOLOGACAO";
    private const string OutraMateria = "RESULTADO_ISENCAO";
    private const string Versao = "0.0.10";
    private static readonly DateTimeOffset Agora = new(2027, 1, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly ICertameDivulgadoRepository _certames = Substitute.For<ICertameDivulgadoRepository>();
    private readonly IAtoDoProcessoRepository _atos = Substitute.For<IAtoDoProcessoRepository>();
    private readonly IDocumentoAPublicarRepository _documentos = Substitute.For<IDocumentoAPublicarRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly ITipoAtoPublicadoReader _tipos = Substitute.For<ITipoAtoPublicadoReader>();
    private readonly IResolvedorFusoInstitucional _fuso = Substitute.For<IResolvedorFusoInstitucional>();
    private readonly List<DocumentoAPublicar> _documentosDoProcesso = [];
    private readonly List<AtoDoProcesso> _atosDoProcesso = [];
    private readonly Dictionary<string, string> _nomesDasCopias = new(StringComparer.Ordinal);
    private Dictionary<Guid, IdentidadeDoItemDoEdital> _itensDoCronograma = [];

    public ListarProdutosPrevistosDoProcessoQueryHandlerTests()
    {
        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(true);
        _atos.ListarDoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_ => _atosDoProcesso.ToList());
        _documentos.ListarDoProcessoAsync(_processoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(_ => _documentosDoProcesso.ToList());
        _codecs.LeAVersao(Versao).Returns(true);
        _fuso.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        TiposVigentes(Materia, OutraMateria);
    }

    private void TiposVigentes(params string[] codigos) =>
        _tipos.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(codigos.Select(c => new TipoAtoPublicadoView(c, $"Nome de {c}", false, true, false, true)).ToList());

    private void Cronograma(IReadOnlyList<FaseCronograma> fases, IReadOnlyList<EtapaProcesso>? etapas = null, ConfiguracaoDivulgacao? divulgacao = null)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2027 — Medicina");
        _itensDoCronograma = IdentidadeDoItemDoEdital.Dos(fases, etapas ?? [.. processo.Etapas]);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            _processoId, new DocumentoCongelado([1], Versao, "canonical-json/sha256@v1", new string('a', 64)),
            Guid.CreateVersion7(), "sub", Agora);
        _processos.ObterVersaoVigenteAsync(_processoId, Agora, Arg.Any<CancellationToken>()).Returns(versao);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(Envelope(processo, fases, etapas, divulgacao)));
    }

    private Dictionary<string, TipoDeAtoCongelado> CopiasDosTiposDeclarados(IReadOnlyList<FaseCronograma> fases, IReadOnlyList<EtapaProcesso>? etapas) =>
        fases.SelectMany(static f => f.Produtos.Select(static p => p.AtoCodigo))
            .Concat((etapas ?? []).SelectMany(static e => e.Produtos.Select(static p => p.AtoCodigo)))
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(static c => c, c => new TipoDeAtoCongelado(c, _nomesDasCopias.GetValueOrDefault(c) ?? $"Cópia de {c}", false, true, false), StringComparer.Ordinal);

    private EnvelopeReidratado Envelope(
        ProcessoSeletivo processo, IReadOnlyList<FaseCronograma> fases, IReadOnlyList<EtapaProcesso>? etapas, ConfiguracaoDivulgacao? divulgacao) =>
        new(new ConfiguracaoPublicada(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, fases),
            new AvaliacaoDeclarada(etapas ?? [.. processo.Etapas], [.. processo.CriteriosDesempate], processo.Classificacao!),
            new VagasDeclaradas([.. processo.DistribuicaoVagas], new(1, false), processo.Fada is not null,
                processo.Fada, null, processo.AtendimentoEspecializado!),
            new ExigenciasDeclaradas([.. processo.DocumentosExigidos], []),
            new ColetaDeclarada([], [], [], [],
                [], [], null),
            new DivulgacaoETaxaDeclaradas(divulgacao, null), null),
            DadosEdital.Criar("001/2027", Agora, Agora.AddDays(30), Guid.CreateVersion7()).Value!,
            new string('a', 64), "America/Sao_Paulo", retificacao: null, conformidade: null, dadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada(TiposDeAtoCongelados: CopiasDosTiposDeclarados(fases, etapas)));

    private static FaseCronograma Fase(string codigo, int ordem, params ProdutoDaFase[] produtos) =>
        FaseDeOrigem(Guid.CreateVersion7(), codigo, ordem, produtos);

    private static FaseCronograma FaseDeOrigem(Guid origem, string codigo, int ordem, params ProdutoDaFase[] produtos) =>
        FaseCronograma.Criar(Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(origem, codigo, OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(ordem, Inicio: Agora, Fim: Agora.AddDays(10), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: produtos, RegraRecurso: null),
            bancasRequeridas: []).Value!;

    private static EtapaProcesso Etapa(string nome, string? faseCodigo, params ProdutoDaEtapa[] produtos)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa(Nome: nome, Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(CadastrosVivos.IdentidadeDe("PROVA_OBJETIVA"), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false).Value!, Ordem: 1, FaseCodigo: faseCodigo),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
        etapa.DefinirProdutos(produtos).IsSuccess.Should().BeTrue();
        return etapa;
    }

    private DocumentoAPublicar Documento()
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            _processoId, FinalidadeDoDocumento.DocumentoDeAto, "lista.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(2048, new string('c', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        _documentosDoProcesso.Add(documento);
        return documento;
    }

    private AtoDoProcesso Publicar(string tipo, Guid? produtoId, Guid? corrige = null, DateTimeOffset? publicadoEm = null)
    {
        AtoDoProcesso ato = AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), _processoId, tipo, $"Nome de {tipo}", "5/2027", new DateOnly(2027, 1, 20),
                "Diretor do CEPS", "ceps", "psm-medicina-2027", Documento().Id, [],
                PublicacaoDoItem: PublicacaoDoItemDe(produtoId, corrige), AtoCorrigidoId: corrige, MotivoDaCorrecao: corrige is null ? null : "Erro de digitação"),
            publicadoEm ?? Agora.AddMinutes(-10 + _atosDoProcesso.Count)).Value!;
        _atosDoProcesso.Add(ato);
        return ato;
    }

    private PublicacaoDoItemDoEdital? PublicacaoDoItemDe(Guid? produtoId, Guid? corrige) => produtoId switch
    {
        null => null,
        { } id when corrige is null => PublicacaoDoItemDoEdital.Original(_itensDoCronograma[id], PublicacaoDoItemDoEdital.PrimeiroCiclo),
        { } id => PublicacaoDoItemDoEdital.Correcao(_itensDoCronograma[id]),
    };

    private async Task<Result<ProdutosPrevistosDoProcessoDto>> Consultar() =>
        await new ListarProdutosPrevistosDoProcessoQueryHandler(
            new ConfiguracaoVigenteDoProcesso(_processos, _codecs), new LeituraDosCiclosDosItens(_atos, new DeclaracoesDeCicloNovoDasVersoes(_processos, _codecs)), _documentos, _certames, _tipos, _fuso, new RelogioFixo(Agora))
            .Handle(new ListarProdutosPrevistosDoProcessoQuery(_processoId), CancellationToken.None);

    private async Task<ProdutoPrevistoDto> ItemDaFase(Guid produtoId)
    {
        Result<ProdutosPrevistosDoProcessoDto> resultado = await Consultar();
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!.Fases.SelectMany(f => f.Produtos).Single(p => p.Id == produtoId);
    }

    private static (ProdutoDaFase Preliminar, ProdutoDaFase Definitivo) Par(string materia = Materia) =>
        (ProdutoDaFase.Criar(materia, PapelDaPublicacaoPrevista.Preliminar), ProdutoDaFase.Criar(materia, PapelDaPublicacaoPrevista.Definitivo));

    [Fact(DisplayName = "A consulta mostra a política de divulgação que a versão congelou, e o piso quando ela não declarou")]
    public async Task Consultar_ExibeAPoliticaDeDivulgacaoDaVersao()
    {
        (ProdutoDaFase preliminar, _) = Par();
        ConfiguracaoDivulgacao ampliada = ConfiguracaoDivulgacao.Criar(
            [ConfiguracaoDivulgacao.NumeroInscricao, ConfiguracaoDivulgacao.Nome], "Lista nominal exigida pelo edital").Value!;

        Cronograma([Fase("HOMOLOGACAO_INSCRICOES", 1, preliminar)], divulgacao: ampliada);
        (await Consultar()).Value!.PoliticaDeDivulgacao.CamposPublicos
            .Should().BeEquivalentTo([ConfiguracaoDivulgacao.NumeroInscricao, ConfiguracaoDivulgacao.Nome]);

        Cronograma([Fase("HOMOLOGACAO_INSCRICOES", 1, preliminar)]);
        (await Consultar()).Value!.PoliticaDeDivulgacao.CamposPublicos
            .Should().Equal(ConfiguracaoDivulgacao.NumeroInscricao);
    }

    [Fact(DisplayName = "Preliminar e definitivo da mesma matéria vêm abertos, e o definitivo diz que espera o preliminar")]
    public async Task Handle_PreliminarEDefinitivoAbertos_DefinitivoNaoPodeSair()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);

        Result<ProdutosPrevistosDoProcessoDto> resultado = await Consultar();

        ProdutoPrevistoDto[] produtos = [.. resultado.Value!.Fases.Single().Produtos];
        produtos.Select(p => p.Situacao.Codigo).Should().AllBeEquivalentTo("ABERTO");
        produtos.Single(p => p.Id == preliminar.Id).PodePublicar.Should().BeTrue();
        produtos.Select(p => p.Papel!.Codigo).Should().BeEquivalentTo("PRELIMINAR", "DEFINITIVO");
        ProdutoPrevistoDto doDefinitivo = produtos.Single(p => p.Id == definitivo.Id);
        doDefinitivo.PodePublicar.Should().BeFalse();
        doDefinitivo.Impedimento!.Motivo.Codigo.Should().Be("PRELIMINAR_NAO_PUBLICADO");
        doDefinitivo.Impedimento.Mensagem.Should().NotBeNullOrWhiteSpace();
    }

    [Fact(DisplayName = "O item publicado continua publicado quando a versão seguinte o declara com produtos de Id novo, em outra ordem")]
    public async Task Handle_ProdutosRecriadosEmOutraOrdem_ItemSegueDePublicado()
    {
        Guid origem = Guid.CreateVersion7();
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        Cronograma([FaseDeOrigem(origem, "INSCRICAO", 1, preliminar, definitivo)]);
        AtoDoProcesso ato = Publicar(Materia, preliminar.Id);
        (ProdutoDaFase preliminarRecriado, ProdutoDaFase definitivoRecriado) = Par();
        Cronograma([Fase("HOMOLOGACAO_INSCRICOES", 1), FaseDeOrigem(origem, "INSCRICAO", 2, preliminarRecriado, definitivoRecriado)]);

        ProdutoPrevistoDto doPreliminar = await ItemDaFase(preliminarRecriado.Id);
        ProdutoPrevistoDto doDefinitivo = await ItemDaFase(definitivoRecriado.Id);

        doPreliminar.Situacao.Codigo.Should().Be("PUBLICADO");
        doPreliminar.Ato!.Id.Should().Be(ato.Id);
        doPreliminar.Impedimento!.Motivo.Codigo.Should().Be("JA_PUBLICADO");
        doDefinitivo.PodePublicar.Should().BeTrue("o preliminar da matéria já saiu, ainda que o produto dele tenha Id novo");
    }

    [Fact(DisplayName = "Publicado o preliminar, ele aparece com ato e documento e o definitivo passa a poder sair")]
    public async Task Handle_PreliminarPublicado_LiberaODefinitivo()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);
        AtoDoProcesso ato = Publicar(Materia, preliminar.Id);
        ProdutoPrevistoDto doPreliminar = await ItemDaFase(preliminar.Id);
        ProdutoPrevistoDto doDefinitivo = await ItemDaFase(definitivo.Id);
        doPreliminar.Situacao.Codigo.Should().Be("PUBLICADO");
        doPreliminar.Ato!.Id.Should().Be(ato.Id);
        doPreliminar.Ato.Numero.Should().Be("5/2027");
        doPreliminar.Ato.DocumentoPrincipal.NomeArquivo.Should().Be("lista.pdf");
        doPreliminar.PodePublicar.Should().BeFalse();
        doPreliminar.Impedimento!.Motivo.Codigo.Should().Be("JA_PUBLICADO");
    }

    [Fact(DisplayName = "O preliminar de outra matéria não libera o definitivo")]
    public async Task Handle_PreliminarDeOutraMateria_NaoLibera()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        (ProdutoDaFase outroPreliminar, ProdutoDaFase outroDefinitivo) = Par(OutraMateria);
        Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo, outroPreliminar, outroDefinitivo)]);
        Publicar(OutraMateria, outroPreliminar.Id);

        (await ItemDaFase(definitivo.Id)).Impedimento!.Motivo.Codigo.Should().Be("PRELIMINAR_NAO_PUBLICADO");
        (await ItemDaFase(outroDefinitivo.Id)).PodePublicar.Should().BeTrue();
    }

    [Fact(DisplayName = "O definitivo não espera o preliminar de outra fase")]
    public async Task Handle_PreliminarDeOutraFase_NaoEhEsperado()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        ProdutoDaFase definitivoDaOutraFase = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Definitivo);
        Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo), Fase("ISENCAO", 2, definitivoDaOutraFase)]);
        Publicar(Materia, preliminar.Id);

        // Sem preliminar declarado na própria fase, o definitivo não espera nada.
        (await ItemDaFase(definitivoDaOutraFase.Id)).PodePublicar.Should().BeTrue();
        (await ItemDaFase(definitivo.Id)).PodePublicar.Should().BeTrue();
    }

    [Fact(DisplayName = "O definitivo da fase espera o preliminar do mesmo tipo de ato da própria fase, e não o de outro tipo")]
    public async Task Handle_CicloNaPropriaFase_DefinitivoEsperaOPreliminarDoMesmoTipo()
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaFase preliminarOutroTipo = ProdutoDaFase.Criar(OutraMateria, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaFase definitivo = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Definitivo);
        Cronograma([Fase("AVALIACAO", 1, preliminar, preliminarOutroTipo, definitivo)]);

        (await ItemDaFase(definitivo.Id)).Impedimento!.Motivo.Codigo.Should().Be("PRELIMINAR_NAO_PUBLICADO");

        Publicar(OutraMateria, preliminarOutroTipo.Id);
        (await ItemDaFase(definitivo.Id)).Impedimento!.Motivo.Codigo.Should().Be(
            "PRELIMINAR_NAO_PUBLICADO", "o preliminar de outro tipo de ato não libera o definitivo");

        Publicar(Materia, preliminar.Id);
        (await ItemDaFase(definitivo.Id)).PodePublicar.Should().BeTrue();
    }

    [Fact(DisplayName = "O preliminar de uma fase não é esperado pelo definitivo do mesmo tipo de outra fase")]
    public async Task Handle_PreliminarDeOutraFaseDoMesmoTipo_NaoEhEsperado()
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaFase definitivo = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Definitivo);
        Cronograma([Fase("PROVA", 1, preliminar), Fase("RESULTADO", 2, definitivo)]);

        (await ItemDaFase(definitivo.Id)).PodePublicar.Should().BeTrue();
    }

    [Fact(DisplayName = "A correção de uma lista publicada entra na cadeia e não substitui a primeira publicação")]
    public async Task Handle_Correcao_EntraNaCadeiaDoProduto()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);
        AtoDoProcesso primeira = Publicar(Materia, preliminar.Id);
        AtoDoProcesso errata = Publicar("ERRATA", null, corrige: primeira.Id);
        AtoDoProcesso retificacao = Publicar("RETIFICACAO", null, corrige: errata.Id);

        ProdutoPrevistoDto doPreliminar = await ItemDaFase(preliminar.Id);

        doPreliminar.Ato!.Id.Should().Be(primeira.Id);
        doPreliminar.Situacao.Codigo.Should().Be("PUBLICADO");
        doPreliminar.Correcoes.Select(c => c.Id).Should().Equal(errata.Id, retificacao.Id);
    }

    [Fact(DisplayName = "Os itens de etapa vêm sob a fase da etapa, e a etapa sem fase vem à parte")]
    public async Task Handle_ProdutosDeEtapa_AgrupadosSobAFase()
    {
        ProdutoDaEtapa gabarito = ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaEtapa semFase = ProdutoDaEtapa.Criar(OutraMateria, null);
        ProdutoDaFase daFase = ProdutoDaFase.Criar(OutraMateria, null);
        Cronograma(
            [Fase("AVALIACAO", 1, daFase), Fase("RESULTADO", 2)],
            [Etapa("Prova objetiva", "AVALIACAO", gabarito), Etapa("Entrevista", null, semFase)]);
        Result<ProdutosPrevistosDoProcessoDto> resultado = await Consultar();

        ConferirProdutosAgrupados(resultado.Value!, daFase, gabarito, semFase);
    }

    private static void ConferirProdutosAgrupados(
        ProdutosPrevistosDoProcessoDto resultado, ProdutoDaFase daFase, ProdutoDaEtapa gabarito, ProdutoDaEtapa semFase)
    {
        FaseComProdutosPrevistosDto avaliacao = resultado.Fases.Single(f => f.Codigo == "AVALIACAO");
        avaliacao.Produtos.Select(p => p.Id).Should().Equal(daFase.Id);
        avaliacao.Etapas.Single().Nome.Should().Be("Prova objetiva");
        avaliacao.Etapas.Single().Produtos.Single().Id.Should().Be(gabarito.Id);
        resultado.Fases.Single(f => f.Codigo == "RESULTADO").Etapas.Should().BeEmpty();
        resultado.EtapasSemFase.Single().Produtos.Single().Id.Should().Be(semFase.Id);
    }

    [Fact(DisplayName = "Tipo de ato sem versão vigente no catálogo impede a publicação")]
    public async Task Handle_TipoNaoVigente_Impede()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _nomesDasCopias[Materia] = "Resultado da homologação";
        Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);
        TiposVigentes();

        ProdutoPrevistoDto doPreliminar = await ItemDaFase(preliminar.Id);

        doPreliminar.PodePublicar.Should().BeFalse();
        doPreliminar.Impedimento!.Motivo.Codigo.Should().Be("TIPO_DE_ATO_NAO_VIGENTE");
        doPreliminar.Impedimento.Mensagem.Should().Be("O tipo de ato 'Resultado da homologação' não tem versão vigente no catálogo de Publicações.");
        doPreliminar.TipoNome.Should().Be("Resultado da homologação");
    }

    [Fact(DisplayName = "O nome do tipo no item é o da cópia guardada na versão publicada, ainda que o catálogo vigente o chame de outro nome")]
    public async Task Handle_CatalogoMudouONome_ItemUsaONomeDaCopia()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _nomesDasCopias[Materia] = "Resultado da homologação";
        Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);

        ProdutoPrevistoDto item = await ItemDaFase(preliminar.Id);

        item.TipoNome.Should().Be("Resultado da homologação").And.NotBe($"Nome de {Materia}");
        item.Impedimento.Should().BeNull();
    }

    [Fact(DisplayName = "Duas versões vigentes do mesmo tipo no catálogo não derrubam a consulta")]
    public async Task Handle_TipoComDuasVersoesVigentes_NaoFalha()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);
        _tipos.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([
                new TipoAtoPublicadoView(Materia, "Primeira versão", false, true, false, true),
                new TipoAtoPublicadoView(Materia, "Segunda versão", false, true, false, true),
            ]);

        (await ItemDaFase(preliminar.Id)).PodePublicar.Should().BeTrue();
    }

    [Fact(DisplayName = "Processo sem versão vigente devolve a recusa nomeada, e processo inexistente devolve não encontrado")]
    public async Task Handle_SemVersaoVigente_DistingueDeInexistente()
    {
        Result<ProdutosPrevistosDoProcessoDto> semVersao = await Consultar();
        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(false);
        Result<ProdutosPrevistosDoProcessoDto> inexistente = await Consultar();

        semVersao.Error!.Code.Should().Be("Snapshot.VigenteAusente");
        inexistente.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }
    [Fact(DisplayName = "Documentos previstos incluem correção e substituição da divulgação")]
    public async Task Handle_DivulgacaoComCorrecaoESubstituicao_DocumentosPrevistosIncluemRelacoes()
    {
        (ProdutoDaFase preliminar, _) = Par();
        Cronograma([Fase("INSCRICAO", 1, preliminar)]);
        AtoDoProcesso ato = Publicar(Materia, preliminar.Id);
        CertameDivulgado divulgado = CertameDivulgadoDeTeste.Divulgado(_processoId, CertameDivulgadoDeTeste.Projecao(_processoId));
        divulgado.AbrirEntradaDoAto(new(ato.Id, 1, "Resultado", null, null, null, new DateOnly(2026, 12, 10)));
        divulgado.AbrirEntradaDoAto(new(Guid.CreateVersion7(), null, "Errata", null, ato.Id, null, new DateOnly(2026, 12, 10)));
        divulgado.AbrirEntradaDoAto(new(Guid.CreateVersion7(), null, "Resultado", null, null, ato.Id, new DateOnly(2026, 12, 10)));
        _certames.ObterParaLeituraAsync(_processoId, Arg.Any<CancellationToken>()).Returns(divulgado);
        AtoDoProcessoDto resultado = (await ItemDaFase(preliminar.Id)).Ato!;
        AtoDivulgado entrada = divulgado.AtosDivulgados.Single(a => a.AtoId == ato.Id);
        resultado.CorrigidaPor.Should().BeEquivalentTo(new { entrada.CorrigidaPor!.AtoId, entrada.CorrigidaPor.TipoNome, entrada.CorrigidaPor.Numero, Natureza = new { Codigo = "ERRATA", Rotulo = "Errata" } });
        entrada.SubstituidaPor.Should().NotBeNull();
        resultado.SubstituidaPor.Should().BeEquivalentTo(entrada.SubstituidaPor);
        await _certames.Received(1).ObterParaLeituraAsync(_processoId, Arg.Any<CancellationToken>());
    }

}
