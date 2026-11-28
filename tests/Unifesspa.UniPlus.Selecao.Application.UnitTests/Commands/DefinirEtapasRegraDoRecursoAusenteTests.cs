namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

/// <summary>
/// O código e a versão da regra de prazo do recurso da etapa, ausentes ou em branco, são recusados no campo, com a recusa da
/// regra que o catálogo não reconhece, sem consultar o catálogo e junto das demais recusas da etapa.
/// </summary>
public sealed class DefinirEtapasRegraDoRecursoAusenteTests
{
    private const string RegraInvalida = "RecursoDaEtapa.RegraCatalogoInvalida";

    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset FimAntesDoInicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory(DisplayName = "O código da regra ausente, nulo, vazio ou em branco é recusado no campo, sem consultar o catálogo")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_CodigoDaRegraAusente_RecusaOCampo(string? codigo)
    {
        IRegraCatalogoReader regras = Substitute.For<IRegraCatalogoReader>();

        Result resultado = await DefinirAsync(regras, Recurso(codigo, "v1"));

        Recusas(resultado).Should().Equal(("etapas[0].recursos[0].regraCodigo", RegraInvalida));
        await regras.DidNotReceiveWithAnyArgs().ObterAsync(default!, default!, default);
    }

    [Theory(DisplayName = "A versão da regra ausente, nula, vazia ou em branco é recusada no campo, sem consultar o catálogo")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_VersaoDaRegraAusente_RecusaOCampo(string? versao)
    {
        IRegraCatalogoReader regras = Substitute.For<IRegraCatalogoReader>();

        Result resultado = await DefinirAsync(regras, Recurso("RECURSO_PRAZO_CONTADO_DA_PUBLICACAO_DO_ATO", versao));

        Recusas(resultado).Should().Equal(("etapas[0].recursos[0].regraVersao", RegraInvalida));
        await regras.DidNotReceiveWithAnyArgs().ObterAsync(default!, default!, default);
    }

    [Fact(DisplayName = "O código e a versão da regra ausentes são recusados nos dois campos, na mesma resposta")]
    public async Task Handle_CodigoEVersaoAusentes_RecusaOsDois()
    {
        Result resultado = await DefinirAsync(Substitute.For<IRegraCatalogoReader>(), Recurso(null, null));

        Recusas(resultado).Should().Equal(
            ("etapas[0].recursos[0].regraCodigo", RegraInvalida),
            ("etapas[0].recursos[0].regraVersao", RegraInvalida));
    }

    [Fact(DisplayName = "A recusa da regra ausente não repete o valor recebido nem o dos demais campos")]
    public async Task Handle_RegraAusente_NaoRepeteOValorRecebido()
    {
        Result resultado = await DefinirAsync(Substitute.For<IRegraCatalogoReader>(), Recurso("   ", "v-recebida"));

        resultado.Errors.Select(static e => e.Error.Message).Should().OnlyContain(m => !m.Contains("v-recebida", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "A regra ausente vem junto do período invertido da etapa")]
    public async Task Handle_RegraAusenteEPeriodoInvertido_RecusaAsDuas()
    {
        Result resultado = await DefinirAsync(
            Substitute.For<IRegraCatalogoReader>(), Recurso(null, "v1"), inicio: Inicio, fim: FimAntesDoInicio);

        Recusas(resultado).Should().Equal(
            ("etapas[0].fim", "EtapaProcesso.JanelaInvertida"),
            ("etapas[0].recursos[0].regraCodigo", RegraInvalida));
    }

    private static (string? Campo, string Codigo)[] Recusas(Result resultado) =>
        [.. resultado.Errors.Select(static e => (e.Field, e.Error.Code))];

    private static RecursoDaEtapaInput Recurso(string? regraCodigo, string? regraVersao) => new(
        EventoInicialDoPrazo.PublicacaoDoAto.Codigo(), regraCodigo, regraVersao,
        48m, "HORAS", false, "SEM_EFEITO_SUSPENSIVO", "RESULTADO_CLASSIFICACAO", null, null, null);

    private static Task<Result> DefinirAsync(
        IRegraCatalogoReader regras, RecursoDaEtapaInput recurso, DateTimeOffset? inicio = null, DateTimeOffset? fim = null)
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        EtapaProcessoInput etapa = new(
            "Prova Objetiva", CaraterEtapa.Classificatoria.Codigo(), TipoProvaObjetivaOrigemId, 1, 1m, null,
            Produtos: [new ProdutoDaEtapaInput("RESULTADO_CLASSIFICACAO", "PRELIMINAR")],
            Inicio: inicio,
            Fim: fim,
            Bancas: [],
            Recursos: [recurso],
            EmiteParecerIndividual: false);
        return Executar(
            new DefinirEtapasCommand(processo.Id, [etapa]),
            RepositorioCom(processo),
            Substitute.For<IUnitOfWork>(),
            cadastros: new(Regras: regras, Atos: CatalogoComOAtoDeResultado()));
    }

    private static ITipoAtoPublicadoReader CatalogoComOAtoDeResultado()
    {
        ITipoAtoPublicadoReader atos = Substitute.For<ITipoAtoPublicadoReader>();
        atos.ObterVigenteAsync("RESULTADO_CLASSIFICACAO", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(AtoDeResultado("RESULTADO_CLASSIFICACAO"));
        return atos;
    }
}
