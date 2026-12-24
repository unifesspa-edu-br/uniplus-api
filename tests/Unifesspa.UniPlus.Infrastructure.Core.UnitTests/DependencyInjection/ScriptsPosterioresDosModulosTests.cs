namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.DependencyInjection;

using System.Reflection;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.Persistencia;

public sealed class ScriptsPosterioresDosModulosTests
{
    private const string MarcaDaDefinicao = "$definicao$";
    private static readonly string[] CriacoesDeGatilho = ["CREATE TRIGGER", "CREATE OR REPLACE TRIGGER", "CREATE CONSTRAINT TRIGGER"];

    [Fact(DisplayName = "Os scripts dos módulos só criam gatilho por plataforma.garantir_gatilho")]
    public async Task ScriptsDosModulos_SoCriamGatilhoPelaFuncaoCompartilhada()
    {
        List<ScriptSql> scripts = [];
        foreach (Assembly assembly in ScriptsDasContribuicoes.Assemblies(MonolitoDbContext.ContribuicoesDoMonolito))
            scripts.AddRange((await ScriptsSqlDoModulo.DescobrirAsync(assembly, CancellationToken.None)).Pos);

        scripts.Should().NotBeEmpty();
        scripts.Where(static script => CriaGatilhoForaDaFuncao(script.Texto)).Select(static script => script.Nome)
            .Should().BeEmpty("cada gatilho deve ser criado por plataforma.garantir_gatilho, que só o troca quando ele muda");
    }

    [Theory(DisplayName = "A conferência reconhece o gatilho criado fora da função, em qualquer escrita, e aceita o que só se retira")]
    [InlineData("DROP TRIGGER IF EXISTS t ON e.a; CREATE TRIGGER t BEFORE DELETE ON e.a", true)]
    [InlineData("create  or\n replace trigger t BEFORE DELETE ON e.a", true)]
    [InlineData("CREATE CONSTRAINT TRIGGER t AFTER INSERT ON e.a", true)]
    [InlineData("SELECT plataforma.garantir_gatilho('e.a', 't', $definicao$CREATE TRIGGER t BEFORE DELETE ON e.a$definicao$);", false)]
    [InlineData("DROP TRIGGER IF EXISTS t ON e.a;", false)]
    public void CriaGatilhoForaDaFuncao_ReconheceAEscrita(string script, bool esperado)
    {
        ArgumentNullException.ThrowIfNull(script);

        CriaGatilhoForaDaFuncao(script).Should().Be(esperado);
    }

    private static bool CriaGatilhoForaDaFuncao(string script)
    {
        string foraDasDefinicoes = string.Join(' ', script.Split(MarcaDaDefinicao).Where(static (_, posicao) => posicao % 2 == 0));
        string emUmaLinha = string.Join(' ', foraDasDefinicoes.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return CriacoesDeGatilho.Any(criacao => emUmaLinha.Contains(criacao, StringComparison.OrdinalIgnoreCase));
    }
}
