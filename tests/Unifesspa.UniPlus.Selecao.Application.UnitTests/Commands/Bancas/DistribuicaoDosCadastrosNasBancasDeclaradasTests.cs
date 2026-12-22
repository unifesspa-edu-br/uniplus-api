namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O limite de cadastros e a forma de atribuição declarados nas bancas da fase e da etapa são conferidos juntos das demais declarações da banca e gravados na banca.</summary>
public sealed class DistribuicaoDosCadastrosNasBancasDeclaradasTests
{
    private static readonly TipoBancaView TipoDocumental = new(Guid.CreateVersion7(), TipoDeBanca.AnaliseDocumental, "Banca de análise documental", null, null, PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.AnaliseDocumental]);
    private static readonly string Banca1 = $"{TipoDeBanca.AnaliseDocumental.Rotulo()} 1";
    private static readonly string Banca2 = $"{TipoDeBanca.AnaliseDocumental.Rotulo()} 2";

    [Fact]
    public async Task Fase_Declarada_GravaNaBanca()
    {
        Result<List<BancaMontada<BancaRequerida>>> resultado = await (await MontagemDaFase()).MontarAsync(Fase(DaFase(4m, "AUTOMATICA")), 0, [], CancellationToken.None);

        BancaRequerida banca = resultado.Value!.Single().Banca;
        (banca.Distribuicao.LimiteDeCadastrosPorAvaliador, banca.Distribuicao.FormaDeAtribuicaoAosAvaliadores).Should().Be((4, FormaDeAtribuicaoAosAvaliadores.Automatica));
    }

    [Theory(DisplayName = "O critério de atribuição do recurso é gravado na banca da fase e na da etapa; omitido, sai do rascunho")]
    [InlineData("PREFERIR_QUEM_AVALIOU", CriterioDeAtribuicaoDoRecurso.PreferirQuemAvaliou)]
    [InlineData(null, null)]
    public async Task Criterio_DeclaradoOuOmitido_GravaNaBanca(string? codigo, CriterioDeAtribuicaoDoRecurso? esperado)
    {
        EtapaProcesso etapa = NovaEtapa();
        Result<List<BancaMontada<BancaRequerida>>> daFase = await (await MontagemDaFase())
            .MontarAsync(Fase(DaFase(null, "MANUAL") with { CriterioDeAtribuicaoDoRecurso = codigo }), 0, [], CancellationToken.None);
        Result<List<BancaMontada<BancaDaEtapa>>> daEtapa = await (await Declaracao())
            .DeclararAsync(etapa, Entrada(DaEtapa(null, "MANUAL") with { CriterioDeAtribuicaoDoRecurso = codigo }), CancellationToken.None);

        daEtapa.IsSuccess.Should().BeTrue();
        daFase.Value!.Single().Banca.Distribuicao.CriterioDeAtribuicaoDoRecurso.Should().Be(esperado);
        etapa.Bancas.Single().Distribuicao.CriterioDeAtribuicaoDoRecurso.Should().Be(esperado);
    }

    [Fact(DisplayName = "O critério desconhecido é recusado já na gravação, no campo dele")]
    public async Task Criterio_Desconhecido_RecusaNaGravacao()
    {
        Result<List<BancaMontada<BancaRequerida>>> resultado = await (await MontagemDaFase())
            .MontarAsync(Fase(DaFase(null, null) with { CriterioDeAtribuicaoDoRecurso = "EXIGIR_MESMA_COMPOSICAO" }), 0, [], CancellationToken.None);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should()
            .Equal(("fases[0].bancasRequeridas[0].criterioDeAtribuicaoDoRecurso", BancaErrorCodes.CriterioDeAtribuicaoDoRecursoInvalido));
    }

    [Fact]
    public async Task Fase_Ausente_GravaSemDistribuicao()
    {
        Result<List<BancaMontada<BancaRequerida>>> resultado = await (await MontagemDaFase()).MontarAsync(Fase(DaFase(null, null)), 0, [], CancellationToken.None);

        BancaRequerida banca = resultado.Value!.Single().Banca;
        (banca.Distribuicao.LimiteDeCadastrosPorAvaliador, banca.Distribuicao.FormaDeAtribuicaoAosAvaliadores).Should().Be((null, null));
    }

    [Fact]
    public async Task Fase_InvalidaJuntoDeOutraRecusaIndependente_AcumulaNaOrdemEComTexto()
    {
        BancaRequeridaInput invalida = DaFase(0m, "SORTEIO") with { ConsequenciaDaAusencia = "INVALIDA" };
        BancaRequeridaInput segunda = DaFase(null, "OUTRA");

        Result<List<BancaMontada<BancaRequerida>>> resultado = await (await MontagemDaFase()).MontarAsync(Fase(invalida, segunda), 3, [], CancellationToken.None);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("fases[3].bancasRequeridas[0].consequenciaDaAusencia", BancaErrorCodes.ConsequenciaDaAusenciaInvalida, "A consequência da ausência não é uma opção conhecida."),
            ("fases[3].bancasRequeridas[0].limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido, $"O limite de cadastros \"0\" informado na banca \"{Banca1}\" não é aceito. Informe um número inteiro maior que zero."),
            ("fases[3].bancasRequeridas[0].formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida, $"A forma de atribuição \"SORTEIO\" informada na banca \"{Banca1}\" não é aceita. Use automática, manual ou escolha pelo avaliador."),
            ("fases[3].bancasRequeridas[1].formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida, $"A forma de atribuição \"OUTRA\" informada na banca \"{Banca2}\" não é aceita. Use automática, manual ou escolha pelo avaliador."));
    }

    [Fact]
    public async Task Fase_LimiteComFracao_RecusaCitandoOValor()
    {
        Result<List<BancaMontada<BancaRequerida>>> resultado = await (await MontagemDaFase()).MontarAsync(Fase(DaFase(2.5m, null)), 0, [], CancellationToken.None);

        resultado.Errors.Should().ContainSingle().Which.Error.Message.Should().Contain("\"2,5\"");
    }

    [Fact]
    public async Task Etapa_Declarada_GravaNaBanca()
    {
        EtapaProcesso etapa = NovaEtapa();

        Result<List<BancaMontada<BancaDaEtapa>>> resultado = await (await Declaracao()).DeclararAsync(etapa, Entrada(DaEtapa(7m, "ESCOLHA_DO_AVALIADOR")), CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        BancaDaEtapa banca = etapa.Bancas.Single();
        (banca.Distribuicao.LimiteDeCadastrosPorAvaliador, banca.Distribuicao.FormaDeAtribuicaoAosAvaliadores).Should().Be((7, FormaDeAtribuicaoAosAvaliadores.EscolhaDoAvaliador));
    }

    [Fact]
    public async Task Etapa_OmitidaNoPutIntegral_RetiraADeclaracao()
    {
        EtapaProcesso etapa = NovaEtapa();
        await (await Declaracao()).DeclararAsync(etapa, Entrada(DaEtapa(7m, "MANUAL")), CancellationToken.None);
        Guid id = etapa.Bancas.Single().Id;

        Result<List<BancaMontada<BancaDaEtapa>>> resultado = await (await Declaracao()).DeclararAsync(etapa, Entrada(DaEtapa(null, null) with { Id = id }), CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        (etapa.Bancas.Single().Distribuicao.LimiteDeCadastrosPorAvaliador, etapa.Bancas.Single().Distribuicao.FormaDeAtribuicaoAosAvaliadores).Should().Be((null, null));
    }

    [Fact]
    public async Task Etapa_InvalidaJuntoDeOutraRecusaIndependente_AcumulaNaOrdemEComTexto()
    {
        BancaDaEtapaInput invalida = DaEtapa(-1m, "SORTEIO") with { ConsequenciaDaAusencia = "INVALIDA" };

        Result<List<BancaMontada<BancaDaEtapa>>> resultado = await (await Declaracao()).DeclararAsync(NovaEtapa(), Entrada(invalida), CancellationToken.None);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("bancas[0].consequenciaDaAusencia", BancaErrorCodes.ConsequenciaDaAusenciaInvalida, "A consequência da ausência não é uma opção conhecida."),
            ("bancas[0].limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido, $"O limite de cadastros \"-1\" informado na banca \"{Banca1}\" não é aceito. Informe um número inteiro maior que zero."),
            ("bancas[0].formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida, $"A forma de atribuição \"SORTEIO\" informada na banca \"{Banca1}\" não é aceita. Use automática, manual ou escolha pelo avaliador."));
    }

    private static BancaRequeridaInput DaFase(decimal? limite, string? forma) =>
        new(TipoDocumental.Id, [], null, LimiteDeCadastrosPorAvaliador: limite, FormaDeAtribuicaoAosAvaliadores: forma);

    private static BancaDaEtapaInput DaEtapa(decimal? limite, string? forma) =>
        new(TipoDocumental.Id, LimiteDeCadastrosPorAvaliador: limite, FormaDeAtribuicaoAosAvaliadores: forma);

    private static FaseCronogramaInput Fase(params BancaRequeridaInput[] bancas) => new(
        Ordem: 1, TipoFaseId: Guid.CreateVersion7(), Inicio: null, Fim: null, Produtos: [],
        BancasRequeridas: [.. bancas.Select(static banca => banca with { ModalidadesDaConvocacao = ["AC"] })], RegraRecurso: null)
    {
        NoMesmoMomentoDaAnterior = false,
    };

    private static async Task<MontagemDasBancasDaFase> MontagemDaFase()
    {
        ITipoBancaReader tipos = Substitute.For<ITipoBancaReader>();
        tipos.ObterPorIdAsync(TipoDocumental.Id, Arg.Any<CancellationToken>()).Returns(TipoDocumental);

        CadastrosDasFases cadastros = new(
            Substitute.For<ITipoFaseReader>(), Substitute.For<IResolvedorDaUnidadeResponsavel>(), tipos, Substitute.For<ICategoriaDocumentoReader>(),
            Substitute.For<IRegraCatalogoReader>(), Substitute.For<IDadoCandidatoReader>(), TestSupport.CadastrosVivos.Modalidades());
        await cadastros.ModalidadesDaConvocacao.LerAsync([["AC"]], CancellationToken.None);
        return new(cadastros, new ChavesDasBancasDoProcesso(), CatalogoDasBancasDeTeste.Processo());
    }

    private static async Task<DeclaracaoDasBancasDaEtapa> Declaracao() => new(new LeituraMemoizada<Guid, TipoBancaView>(
        (tipoId, _) => Task.FromResult<TipoBancaView?>(tipoId == TipoDocumental.Id ? TipoDocumental : null)), await CatalogoDasBancasDeTeste.ModalidadesAsync(), new ChavesDasBancasDoProcesso(), CatalogoDasBancasDeTeste.Catalogos(), CatalogoDasBancasDeTeste.Processo());

    private static EtapaProcessoInput Entrada(params BancaDaEtapaInput[] bancas) => new(
        "Prova oral", CaraterEtapa.Classificatoria.Codigo(), Guid.CreateVersion7(), 1, CondicaoDoPublico: null, 1m, null, Produtos: [], Bancas: [.. bancas.Select(static banca => banca with { ModalidadesDaConvocacao = ["AC"] })], Recursos: []);

    private static EtapaProcesso NovaEtapa() => EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
        new IdentificacaoDaEtapa(Nome: "Prova oral", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA_ORAL", "Prova oral", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: null),
        new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
}
