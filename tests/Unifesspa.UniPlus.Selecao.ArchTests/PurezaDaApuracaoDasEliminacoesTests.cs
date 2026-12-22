namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Fluent;
using ArchUnitNET.xUnit;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

public sealed class PurezaDaApuracaoDasEliminacoesTests
{
    [Theory(DisplayName = "A apuração das eliminações e a nota da oferta não dependem de relógio, catálogo nem leitores")]
    [InlineData("Eliminacao")]
    [InlineData("NotaDaOferta")]
    public void Calculo_NaoDependeDeRelogioCatalogoOuLeitores(string pasta)
    {
        IArchRule regra = Types().That()
            .ResideInNamespaceMatching($@"^Unifesspa\.UniPlus\.Selecao\.Domain\.ProcessosSeletivos\.{pasta}(\.|$)")
            .Should().NotDependOnAnyTypesThat().HaveFullName(typeof(TimeProvider).FullName!)
            .AndShould().NotDependOnAnyTypesThat().HaveFullName(typeof(DateTime).FullName!)
            .AndShould().NotDependOnAnyTypesThat().HaveFullName(typeof(DateTimeOffset).FullName!)
            .AndShould().NotDependOnAnyTypesThat().HaveFullName("Unifesspa.UniPlus.Selecao.Domain.Entities.RegraCatalogo")
            .AndShould().NotDependOnAnyTypesThat().HaveFullNameMatching(@"^Unifesspa\.UniPlus\.Selecao\.Domain\.Interfaces\..*(Reader|Repository)$");
        regra.Check(ArquiteturaDaSelecao.Produto);
    }
}
