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
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A forma da sessão e a liberação da declaração declaradas nas bancas da fase e da etapa são conferidas juntas das demais declarações da banca e gravadas na banca.</summary>
public sealed class SessaoELiberacaoNasBancasDeclaradasTests
{
    private static readonly TipoBancaView TipoDocumental = new(Guid.CreateVersion7(), TipoDeBanca.AnaliseDocumental, "Banca de análise documental", null, null, PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.AnaliseDocumental]);
    private static readonly string Banca1 = $"{TipoDeBanca.AnaliseDocumental.Rotulo()} 1";
    private static readonly DateTimeOffset Data = new(2027, 2, 1, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Fase_Declarada_GravaNaBanca()
    {
        Result<List<BancaMontada<BancaRequerida>>> resultado = await (await MontagemDaFase()).MontarAsync(Fase(DaFase(new("PRESENCIAL", "Sala 3"), new(new(Data)))), 0, [], CancellationToken.None);

        BancaRequerida banca = resultado.Value!.Single().Banca;
        (banca.Sessao?.Forma, banca.Sessao?.Local, banca.Liberacao?.Data).Should().Be(("PRESENCIAL", "Sala 3", Data));
    }

    [Fact]
    public async Task Fase_Ausente_GravaSemSessaoENemLiberacao()
    {
        Result<List<BancaMontada<BancaRequerida>>> resultado = await (await MontagemDaFase()).MontarAsync(Fase(DaFase(null, null)), 0, [], CancellationToken.None);

        BancaRequerida banca = resultado.Value!.Single().Banca;
        (banca.Sessao?.Forma, banca.Liberacao?.Data).Should().Be((null, null));
    }

    [Fact]
    public async Task Fase_DeclaracaoDeParticipacaoSemLiberacao_GravaSemLiberacao()
    {
        Result<List<BancaMontada<BancaRequerida>>> resultado = await (await MontagemDaFase()).MontarAsync(Fase(DaFase(null, new(null))), 0, [], CancellationToken.None);

        (resultado.Value!.Single().Banca.Liberacao?.Data).Should().BeNull();
    }

    [Fact]
    public async Task Fase_InvalidaJuntoDeOutraRecusaIndependente_AcumulaNaOrdemEComTexto()
    {
        BancaRequeridaInput invalida = DaFase(new("OUTRA"), new(new(null))) with { ConsequenciaDaAusencia = "INVALIDA", LimiteDeCadastrosPorAvaliador = 0m };

        Result<List<BancaMontada<BancaRequerida>>> resultado = await (await MontagemDaFase()).MontarAsync(Fase(invalida), 3, [], CancellationToken.None);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("fases[3].bancasRequeridas[0].consequenciaDaAusencia", BancaErrorCodes.ConsequenciaDaAusenciaInvalida, "A consequência da ausência não é uma opção conhecida."),
            ("fases[3].bancasRequeridas[0].limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido, $"O limite de cadastros \"0\" informado na banca \"{Banca1}\" não é aceito. Informe um número inteiro maior que zero."),
            ("fases[3].bancasRequeridas[0].formaDaSessao", BancaErrorCodes.FormaDaSessaoIncoerente, $"A forma da sessão \"OUTRA\" informada na banca \"{Banca1}\" não é aceita com os dados enviados. Para sessão presencial, informe só o local; para videoconferência, informe só o endereço institucional de acesso."),
            ("fases[3].bancasRequeridas[0].declaracaoDeParticipacao.liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente, $"A data de liberação da declaração não foi informada na banca \"{Banca1}\". Informe uma data de liberação válida."));
    }

    [Fact]
    public async Task Fase_LiberacaoForaDoUtc_RecusaCitandoOInstante()
    {
        BancaRequeridaInput invalida = DaFase(null, new(new(Data.ToOffset(TimeSpan.FromHours(-3)))));

        Result<List<BancaMontada<BancaRequerida>>> resultado = await (await MontagemDaFase()).MontarAsync(Fase(invalida), 0, [], CancellationToken.None);

        resultado.Errors.Single().Error.Message.Should().Contain("-03:00").And.Contain($"\"{Banca1}\"");
    }

    [Fact]
    public async Task Etapa_Declarada_GravaNaBanca()
    {
        EtapaProcesso etapa = NovaEtapa();

        Result<List<BancaMontada<BancaDaEtapa>>> resultado = await (await Declaracao()).DeclararAsync(etapa, Entrada(DaEtapa(new("VIDEOCONFERENCIA", EnderecoInstitucional: "https://sala.exemplo.test"), new(new(Data)))), CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        BancaDaEtapa banca = etapa.Bancas.Single();
        (banca.Sessao?.Forma, banca.Sessao?.EnderecoInstitucional, banca.Liberacao?.Data).Should().Be(("VIDEOCONFERENCIA", "https://sala.exemplo.test", Data));
    }

    [Fact]
    public async Task Etapa_OmitidaNoPutIntegral_RetiraAsDeclaracoes()
    {
        EtapaProcesso etapa = NovaEtapa();
        await (await Declaracao()).DeclararAsync(etapa, Entrada(DaEtapa(new("PRESENCIAL", "Sala 3"), new(new(Data)))), CancellationToken.None);
        Guid id = etapa.Bancas.Single().Id;

        Result<List<BancaMontada<BancaDaEtapa>>> resultado = await (await Declaracao()).DeclararAsync(etapa, Entrada(DaEtapa(null, null) with { Id = id }), CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        (etapa.Bancas.Single().Sessao?.Forma, etapa.Bancas.Single().Sessao?.Local, etapa.Bancas.Single().Liberacao?.Data).Should().Be((null, null, null));
    }

    [Fact]
    public async Task Etapa_InvalidaJuntoDeOutraRecusaIndependente_AcumulaNaOrdemEComTexto()
    {
        BancaDaEtapaInput invalida = DaEtapa(new("PRESENCIAL", null), new(new(null))) with { ConsequenciaDaAusencia = "INVALIDA" };

        Result<List<BancaMontada<BancaDaEtapa>>> resultado = await (await Declaracao()).DeclararAsync(NovaEtapa(), Entrada(invalida), CancellationToken.None);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("bancas[0].consequenciaDaAusencia", BancaErrorCodes.ConsequenciaDaAusenciaInvalida),
            ("bancas[0].formaDaSessao", BancaErrorCodes.FormaDaSessaoIncoerente),
            ("bancas[0].declaracaoDeParticipacao.liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente));
        resultado.Errors[1].Error.Message.Should().Contain($"\"PRESENCIAL\"").And.Contain($"\"{Banca1}\"");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Fase_MarcoComOuSemData_RecusaOMarcoComOCodigoDaLiberacao(bool comData)
    {
        BancaRequeridaInput banca = DaFase(null, new(new(comData ? Data : null, "RESULTADO_DEFINITIVO_PUBLICADO")));

        Result<List<BancaMontada<BancaRequerida>>> resultado = await (await MontagemDaFase()).MontarAsync(Fase(banca), 0, [], CancellationToken.None);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("fases[0].bancasRequeridas[0].declaracaoDeParticipacao.liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente));
        resultado.Errors.Single().Error.Message.Should().Contain("\"RESULTADO_DEFINITIVO_PUBLICADO\"").And.Contain("não é reconhecido");
    }

    [Fact]
    public async Task Etapa_MarcoComDataValida_RecusaOMarco()
    {
        BancaDaEtapaInput banca = DaEtapa(null, new(new(Data, "RESULTADO_DEFINITIVO_PUBLICADO")));

        Result<List<BancaMontada<BancaDaEtapa>>> resultado = await (await Declaracao()).DeclararAsync(NovaEtapa(), Entrada(banca), CancellationToken.None);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("bancas[0].declaracaoDeParticipacao.liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente));
    }

    [Fact]
    public async Task Fase_TodasAsRecusasIndependentes_ComparaASequenciaCompleta()
    {
        BancaRequeridaInput banca = new(Guid.CreateVersion7(), [Guid.CreateVersion7()], new RegraDeDeliberacaoInput { Modo = "INVALIDO" }, ConsequenciaDaAusencia: "INVALIDA",
            LimiteDeCadastrosPorAvaliador: 0m, FormaDeAtribuicaoAosAvaliadores: "SORTEIO", FormaDaSessao: new("OUTRA"), DeclaracaoDeParticipacao: new(new(null, "MARCO")));

        Result<List<BancaMontada<BancaRequerida>>> resultado = await (await MontagemDaFase()).MontarAsync(Fase(banca), 0, [], CancellationToken.None);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(SequenciaDaFase);
    }

    [Fact]
    public async Task Etapa_TodasAsRecusasIndependentes_ComparaASequenciaCompleta()
    {
        BancaDaEtapaInput banca = new(Guid.CreateVersion7(), new RegraDeDeliberacaoInput { Modo = "INVALIDO" }, ConsequenciaDaAusencia: "INVALIDA",
            LimiteDeCadastrosPorAvaliador: 0m, FormaDeAtribuicaoAosAvaliadores: "SORTEIO", FormaDaSessao: new("OUTRA"), DeclaracaoDeParticipacao: new(new(null, "MARCO")));

        Result<List<BancaMontada<BancaDaEtapa>>> resultado = await (await Declaracao()).DeclararAsync(NovaEtapa(), Entrada(banca), CancellationToken.None);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(SequenciaDaEtapa);
    }

    private const string Obrigatorio = "uniplus.validacao.obrigatorio";

    private static readonly (string?, string)[] SequenciaDaFase =
    [
        ("fases[0].bancasRequeridas[0].tipoBancaId", FaseCronogramaErrorCodes.TipoBancaNaoEncontrado),
        ("fases[0].bancasRequeridas[0].categoriasDocumentoIds[0]", FaseCronogramaErrorCodes.CategoriaDocumentoNaoEncontrada),
        ("fases[0].bancasRequeridas[0].regraDeDeliberacao.modo", BancaErrorCodes.ModoDeDeliberacaoInvalido),
        ("fases[0].bancasRequeridas[0].regraDeDeliberacao.integrantes", Obrigatorio),
        ("fases[0].bancasRequeridas[0].regraDeDeliberacao.suplentes", Obrigatorio),
        ("fases[0].bancasRequeridas[0].consequenciaDaAusencia", BancaErrorCodes.ConsequenciaDaAusenciaInvalida),
        ("fases[0].bancasRequeridas[0].limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido),
        ("fases[0].bancasRequeridas[0].formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida),
        ("fases[0].bancasRequeridas[0].formaDaSessao", BancaErrorCodes.FormaDaSessaoIncoerente),
        ("fases[0].bancasRequeridas[0].declaracaoDeParticipacao.liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente),
    ];

    private static readonly (string?, string)[] SequenciaDaEtapa =
    [
        ("bancas[0].tipoBancaId", EtapaProcessoErrorCodes.TipoBancaNaoEncontradoOuInativo),
        ("bancas[0].regraDeDeliberacao.modo", BancaErrorCodes.ModoDeDeliberacaoInvalido),
        ("bancas[0].regraDeDeliberacao.integrantes", Obrigatorio),
        ("bancas[0].regraDeDeliberacao.suplentes", Obrigatorio),
        ("bancas[0].consequenciaDaAusencia", BancaErrorCodes.ConsequenciaDaAusenciaInvalida),
        ("bancas[0].limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido),
        ("bancas[0].formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida),
        ("bancas[0].formaDaSessao", BancaErrorCodes.FormaDaSessaoIncoerente),
        ("bancas[0].declaracaoDeParticipacao.liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente),
    ];

    private static BancaRequeridaInput DaFase(SessaoDaBancaInput? sessao, DeclaracaoDeParticipacaoInput? declaracao) =>
        new(TipoDocumental.Id, [], null, FormaDaSessao: sessao, DeclaracaoDeParticipacao: declaracao);

    private static BancaDaEtapaInput DaEtapa(SessaoDaBancaInput? sessao, DeclaracaoDeParticipacaoInput? declaracao) =>
        new(TipoDocumental.Id, FormaDaSessao: sessao, DeclaracaoDeParticipacao: declaracao);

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
