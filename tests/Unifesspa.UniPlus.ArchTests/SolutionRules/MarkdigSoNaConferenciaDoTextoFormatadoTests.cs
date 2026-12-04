namespace Unifesspa.UniPlus.ArchTests.SolutionRules;

using ArchUnitNET.xUnit;

using Unifesspa.UniPlus.ArchTests.TestSupport;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

public sealed class MarkdigSoNaConferenciaDoTextoFormatadoTests
{
    [Fact]
    public void Produto_ForaDaConferencia_NaoDependeDeMarkdig() =>
        Types().That().Are(ArquiteturaDasTravas.Produto.Types.Where(static tipo =>
                tipo.Assembly.Name.StartsWith("Unifesspa.UniPlus.", StringComparison.Ordinal)
                && tipo.Assembly.Name != "Unifesspa.UniPlus.ArchTests"))
            .And().DoNotResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.Autorizacao\.Application\.TextoFormatado(\.|$)")
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceMatching(@"^Markdig(\.|$)")
            .Check(ArquiteturaDasTravas.Produto);
}
