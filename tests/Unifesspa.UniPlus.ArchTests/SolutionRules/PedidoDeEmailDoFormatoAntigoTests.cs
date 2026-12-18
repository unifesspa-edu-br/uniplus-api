namespace Unifesspa.UniPlus.ArchTests.SolutionRules;

using ArchUnitNET.xUnit;

using Unifesspa.UniPlus.ArchTests.TestSupport;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

public sealed class PedidoDeEmailDoFormatoAntigoTests
{
    [Fact]
    public void PedidoAntigo_ForaDoEnvioDeEmail_NaoTemDependentes() =>
        Types().That().DoNotResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.Infrastructure\.Core\.Email$")
            .And().DoNotResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.ArchTests(\.|$)")
            .And().DoNotResideInNamespaceMatching(@"^Internal\.Generated(\.|$)")
            .Should().NotDependOnAnyTypesThat().HaveFullName("Unifesspa.UniPlus.Infrastructure.Core.Email.PedidoDeEmailDoFormatoAntigo")
            .Check(ArquiteturaDasTravas.Produto);
}
