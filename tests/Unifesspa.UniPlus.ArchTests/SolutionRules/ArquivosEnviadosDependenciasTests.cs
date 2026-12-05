namespace Unifesspa.UniPlus.ArchTests.SolutionRules;

using ArchUnitNET.xUnit;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArchTests.TestSupport;
using Unifesspa.UniPlus.Kernel.Domain.Entities;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

public sealed class ArquivosEnviadosDependenciasTests
{
    [Fact]
    public void ArquivosEnviados_RespeitamAFronteira()
    {
        ConferirReferenciasDosArquivosEnviados();
        Classes().That().ResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.ArquivosEnviados(\.|$)")
            .Should().NotBeAssignableTo(typeof(EntityBase))
            .Check(ArquiteturaDasTravas.Produto);
        ConferirReferenciasDaBase();
    }

    private static void ConferirReferenciasDosArquivosEnviados()
    {
        string[] referencias = [.. ArquiteturaDasTravas.Produto.Assemblies
            .Single(static a => a.Name == "Unifesspa.UniPlus.ArquivosEnviados").ReferencedAssemblyNames];
        referencias.Where(n => n != "Unifesspa.UniPlus.Kernel"
                && n is not ("netstandard" or "mscorlib" or "System")
                && !n.StartsWith("System.", StringComparison.Ordinal))
            .Should().BeEmpty("arquivos enviados depende só do Kernel e do .NET");
    }

    private static void ConferirReferenciasDaBase()
    {
        string[] baseCompartilhada = ["Unifesspa.UniPlus.Kernel", "Unifesspa.UniPlus.Governance.Contracts",
            "Unifesspa.UniPlus.Authorization", "Unifesspa.UniPlus.Regras"];
        ArchUnitNET.Domain.Assembly[] assemblies = [.. ArquiteturaDasTravas.Produto.Assemblies
            .Where(a => baseCompartilhada.Contains(a.Name, StringComparer.Ordinal))];
        assemblies.Select(static a => a.Name).Should().BeEquivalentTo(baseCompartilhada);
        assemblies.Where(static a => a.ReferencedAssemblyNames.Contains("Unifesspa.UniPlus.ArquivosEnviados", StringComparer.Ordinal))
            .Should().BeEmpty("os projetos compartilhados de base não dependem de arquivos enviados");
    }
}
