namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Fluent;
using ArchUnitNET.xUnit;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

public sealed class CodigosDeModalidadeForaDosContratosTests
{
    [Fact]
    public void ContratosEControllers_NaoDependemDosCodigosDeModalidadeDaInscricao()
    {
        IArchRule regra = Types().That().ResideInNamespace("Unifesspa.UniPlus.Selecao.API.Controllers")
            .Or().ResideInNamespace("Unifesspa.UniPlus.Selecao.Contracts")
            .Or().ResideInNamespace("Unifesspa.UniPlus.Selecao.Application.DTOs")
            .Or().ResideInNamespace("Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos")
            .Or().ResideInNamespace("Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes")
            .Or().ResideInNamespace("Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem")
            .Should().NotDependOnAnyTypesThat().HaveFullName(typeof(CodigosDeModalidadeDaInscricao).FullName!);
        regra.Check(ArquiteturaDaSelecao.Produto);
    }
}
