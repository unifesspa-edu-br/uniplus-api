namespace Unifesspa.UniPlus.ArchTests.SolutionRules;

using ArchUnitNET.Fluent.Syntax.Elements.Types;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArchTests.TestSupport;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// A ação da fase se decide só na unidade da fase (ADR-0159): quem a decide não conhece a unidade dona do processo, e por
/// isso não tem como recorrer a ela quando falta a permissão na fase.
/// </summary>
public sealed class AcaoDaFaseNaoUsaAUnidadeDonaTests
{
    [Fact(DisplayName = "O serviço e os filtros das ações da fase não dependem da unidade dona do processo")]
    public void AcaoDaFase_NaoDependeDaUnidadeDona()
    {
        foreach (Type tipo in new[]
        {
            typeof(AcessoAPublicacaoDaFase), typeof(ExigePublicarItemDaFaseAttribute), typeof(ExigePublicarDocumentosDaFaseAttribute),
            typeof(ExigePermissaoNaFaseAttribute), typeof(AcessoAPublicacaoDaChamada), typeof(ExigePublicarResultadoDaChamadaAttribute),
        })
        {
            Types().That().Are(tipo).GetObjects(ArquiteturaDasTravas.Produto)
                .Should().ContainSingle($"sem {tipo.Name} carregado, a conferência passaria vazia");
            ArquiteturaDasTravas.Reprovacoes(SemAUnidadeDona(tipo), ArquiteturaDasTravas.Produto).Should().BeEmpty();
        }
    }

    [Fact(DisplayName = "A conferência reprova quem depende da unidade dona: o filtro da permissão no processo")]
    public void FiltroDoProcesso_EReprovado()
    {
        ArquiteturaDasTravas.Reprovacoes(SemAUnidadeDona(typeof(ExigePermissaoNoProcessoAttribute)), ArquiteturaDasTravas.Produto)
            .Should().NotBeEmpty();
    }

    private static TypesShouldConjunction SemAUnidadeDona(Type tipo) =>
        Types().That().Are(tipo).Should().NotDependOnAny(typeof(IUnidadeDonaDoProcesso));
}
