namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Xunit;

/// <summary>
/// A unidade que publica cada item previsto é a da fase que o declara ou, quando uma etapa o declara, a da fase que
/// contém a etapa, sempre como a versão publicada a registrou.
/// </summary>
public sealed class UnidadeDoItemPrevistoNaVersaoPublicadaTests
{
    private static readonly Guid FaseDaInscricao = Guid.CreateVersion7();
    private static readonly Guid FaseDaHabilitacao = Guid.CreateVersion7();
    private static readonly Guid UnidadeDaInscricao = Guid.CreateVersion7();
    private static readonly Guid UnidadeDaHabilitacao = Guid.CreateVersion7();
    private static readonly Guid ItemDaInscricao = Guid.CreateVersion7();
    private static readonly Guid Convocacao = Guid.CreateVersion7();
    private static readonly Guid ItemDaEtapa = Guid.CreateVersion7();

    [Fact(DisplayName = "O item declarado por uma fase leva à unidade dessa fase, e não à de outra")]
    public void ItemDaFase_LevaAUnidadeDaFaseQueODeclara()
    {
        string versao = Versao().ToJsonString();

        FasesNoEnvelope.DoItemPrevisto(versao, ItemDaInscricao).Should().Be(new UnidadeDaFase(FaseDaInscricao, UnidadeDaInscricao));
        FasesNoEnvelope.DoItemPrevisto(versao, Convocacao).Should().Be(new UnidadeDaFase(FaseDaHabilitacao, UnidadeDaHabilitacao));
    }

    [Fact(DisplayName = "O item declarado por uma etapa leva à unidade da fase que contém a etapa")]
    public void ItemDaEtapa_LevaAUnidadeDaFaseQueContemAEtapa() =>
        FasesNoEnvelope.DoItemPrevisto(Versao().ToJsonString(), ItemDaEtapa)
            .Should().Be(new UnidadeDaFase(FaseDaHabilitacao, UnidadeDaHabilitacao));

    [Fact(DisplayName = "O item que a versão não declara não se resolve")]
    public void ItemNaoDeclarado_NaoSeResolve() =>
        FasesNoEnvelope.DoItemPrevisto(Versao().ToJsonString(), Guid.CreateVersion7()).Should().BeNull();

    [Fact(DisplayName = "O processo sem versão publicada não resolve item algum")]
    public void SemVersaoPublicada_NaoSeResolve() =>
        FasesNoEnvelope.DoItemPrevisto(null, ItemDaInscricao).Should().BeNull();

    [Fact(DisplayName = "O item da etapa que não está em fase alguma não se resolve")]
    public void ItemDeEtapaSemFase_NaoSeResolve()
    {
        JsonObject versao = Versao();
        versao["etapas"]![0]!["faseCodigo"] = null;

        FasesNoEnvelope.DoItemPrevisto(versao.ToJsonString(), ItemDaEtapa).Should().BeNull();
    }

    [Fact(DisplayName = "O item da fase sem unidade responsável não se resolve")]
    public void ItemDeFaseSemUnidade_NaoSeResolve()
    {
        JsonObject versao = Versao();
        versao["cronogramaFases"]!["fases"]![1]!["unidadeResponsavel"] = null;

        FasesNoEnvelope.DoItemPrevisto(versao.ToJsonString(), Convocacao).Should().BeNull();
        FasesNoEnvelope.DoItemPrevisto(versao.ToJsonString(), ItemDaEtapa).Should().BeNull();
    }

    [Theory(DisplayName = "A publicação prevista ilegível é falha, e não item inexistente")]
    [InlineData("""{"etapas":[],"cronogramaFases":{"fases":[{}]}}""")]
    [InlineData("""{"etapas":[],"cronogramaFases":{"fases":[{"publicacoesPrevistas":[1]}]}}""")]
    [InlineData("""{"etapas":[],"cronogramaFases":{"fases":[{"publicacoesPrevistas":[{}]}]}}""")]
    [InlineData("""{"etapas":[{"publicacoesPrevistas":null}],"cronogramaFases":{"fases":[]}}""")]
    [InlineData("""{"etapas":[1],"cronogramaFases":{"fases":[]}}""")]
    [InlineData("""{"etapas":[]}""")]
    [InlineData("""{"cronogramaFases":{"fases":[]}}""")]
    [InlineData("{")]
    public void VersaoIlegivel_Lanca(string versao)
    {
        Action leitura = () => FasesNoEnvelope.DoItemPrevisto(versao, ItemDaInscricao);

        leitura.Should().Throw<PayloadForaDoPerfilCanonicoException>();
    }

    private static JsonObject Versao() => new()
    {
        ["etapas"] = new JsonArray(Etapa()),
        ["cronogramaFases"] = new JsonObject
        {
            ["fases"] = new JsonArray(
                Fase((FaseDaInscricao, "INSCRICAO", 1), UnidadeDaInscricao, Item(ItemDaInscricao, "RESULTADO_HOMOLOGACAO", "PRELIMINAR")),
                Fase((FaseDaHabilitacao, "HABILITACAO", 2), UnidadeDaHabilitacao, Item(Convocacao, "CONVOCACAO", papel: null))),
        },
    };

    private static JsonObject Etapa() => new()
    {
        ["id"] = Guid.CreateVersion7(),
        ["nome"] = "Análise documental",
        ["faseCodigo"] = "HABILITACAO",
        ["publicacoesPrevistas"] = new JsonArray(Item(ItemDaEtapa, "RESULTADO_ANALISE", "PRELIMINAR")),
    };

    private static JsonObject Fase((Guid Id, string Codigo, int Ordem) fase, Guid unidade, JsonObject item) => new()
    {
        ["id"] = fase.Id,
        ["tipoFaseOrigemId"] = Guid.CreateVersion7(),
        ["codigo"] = fase.Codigo,
        ["tipoFaseNome"] = fase.Codigo,
        ["coletaInscricao"] = false,
        ["ordem"] = fase.Ordem,
        ["noMesmoMomentoDaAnterior"] = false,
        ["unidadeResponsavel"] = new JsonObject { ["origemId"] = unidade, ["codigo"] = "U", ["sigla"] = "U", ["nome"] = "Unidade" },
        ["publicacoesPrevistas"] = new JsonArray(item),
    };

    private static JsonObject Item(Guid id, string tipoDoAto, string? papel) =>
        new() { ["id"] = id, ["atoCodigo"] = tipoDoAto, ["papel"] = papel };
}
