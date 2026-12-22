namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Fluent;
using ArchUnitNET.xUnit;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

public sealed class PurezaDaOrdemEDaOcupacaoTests
{
    private const string Politicas = @"^Unifesspa\.UniPlus\.Selecao\.Domain\.ProcessosSeletivos\.";

    [Theory(DisplayName = "A ordem dos candidatos e a ocupação das vagas não dependem de relógio, catálogo nem leitores")]
    [InlineData("OrdemDosCandidatos")]
    [InlineData("OcupacaoDasVagas")]
    public void Calculo_NaoDependeDeRelogioCatalogoOuLeitores(string pasta)
    {
        IArchRule regra = Types().That().ResideInNamespaceMatching($@"{Politicas}{pasta}(\.|$)")
            .Should().NotDependOnAnyTypesThat().HaveFullName(typeof(TimeProvider).FullName!)
            .AndShould().NotDependOnAnyTypesThat().HaveFullName(typeof(DateTime).FullName!)
            .AndShould().NotDependOnAnyTypesThat().HaveFullName(typeof(DateTimeOffset).FullName!)
            .AndShould().NotDependOnAnyTypesThat().HaveFullName("Unifesspa.UniPlus.Selecao.Domain.Entities.RegraCatalogo")
            .AndShould().NotDependOnAnyTypesThat().HaveFullNameMatching(@"^Unifesspa\.UniPlus\.Selecao\.Domain\.Interfaces\..*(Reader|Repository)$");
        regra.Check(ArquiteturaDaSelecao.Produto);
    }

    [Fact(DisplayName = "A ocupação não lê os dados da pessoa candidata nem a ordem de remanejamento antiga")]
    public void Ocupacao_NaoDependeDosDadosDaPessoaNemDaOrdemAntiga()
    {
        IArchRule regra = Types().That().ResideInNamespaceMatching($@"{Politicas}OcupacaoDasVagas(\.|$)")
            .Should().NotDependOnAnyTypesThat().HaveFullName("Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos.CandidatoNaOferta")
            .AndShould().NotDependOnAnyTypesThat().HaveFullName("Unifesspa.UniPlus.Selecao.Domain.Entities.ConfiguracaoCascataRemanejamento");
        regra.Check(ArquiteturaDaSelecao.Produto);
    }
}
