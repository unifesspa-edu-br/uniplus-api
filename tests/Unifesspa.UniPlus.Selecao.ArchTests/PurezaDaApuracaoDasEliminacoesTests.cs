namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Fluent;
using ArchUnitNET.xUnit;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

public sealed class PurezaDaApuracaoDasEliminacoesTests
{
    [Fact]
    public void Eliminacao_NaoDependeDeRelogioCatalogoOuLeitores()
    {
        IArchRule regra = Types().That()
            .ResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.Selecao\.Domain\.ProcessosSeletivos\.Eliminacao(\.|$)")
            .Should().NotDependOnAnyTypesThat().HaveFullName(typeof(TimeProvider).FullName!)
            .AndShould().NotDependOnAnyTypesThat().HaveFullName(typeof(DateTime).FullName!)
            .AndShould().NotDependOnAnyTypesThat().HaveFullName(typeof(DateTimeOffset).FullName!)
            .AndShould().NotDependOnAnyTypesThat().HaveFullName("Unifesspa.UniPlus.Selecao.Domain.Entities.RegraCatalogo")
            .AndShould().NotDependOnAnyTypesThat().HaveFullNameMatching(@"^Unifesspa\.UniPlus\.Selecao\.Domain\.Interfaces\..*(Reader|Repository)$");
        regra.Check(ArquiteturaDaSelecao.Produto);
    }
}
