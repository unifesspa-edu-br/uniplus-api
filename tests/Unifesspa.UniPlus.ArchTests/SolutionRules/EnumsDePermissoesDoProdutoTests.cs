namespace Unifesspa.UniPlus.ArchTests.SolutionRules;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArchTests.Fixtures;
using Unifesspa.UniPlus.ArchTests.TestSupport;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.TestSupport;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// Todo enum com <c>[ModuloDePermissoes]</c> que o código declara está na lista dos enums do produto, que o teste do
/// host confere contra o catálogo registrado: o enum esquecido no registro não passa em silêncio.
/// </summary>
public sealed class EnumsDePermissoesDoProdutoTests
{
    private const string Produto = @"^Unifesspa\.UniPlus\.(?!ArchTests)";
    private const string Exemplos = @"^Unifesspa\.UniPlus\.ArchTests\.Fixtures";

    [Fact]
    public void EnumsDeclarados_SaoOsDaListaDoProduto()
    {
        Declarados(Produto).Should().BeEquivalentTo(EnumsDePermissoesDoProduto.NomesCompletos);
    }

    [Fact]
    public void EnumForaDaLista_ELocalizadoPelaRegra()
    {
        Declarados(Exemplos).Except(EnumsDePermissoesDoProduto.NomesCompletos)
            .Should().ContainSingle().Which.Should().Contain(nameof(FixturesDePermissoes.EnumForaDaLista));
    }

    private static string[] Declarados(string escopo) =>
        [.. Types().That().ResideInNamespaceMatching(escopo)
            .And().AreEnums()
            .And().HaveAnyAttributes(typeof(ModuloDePermissoesAttribute))
            .GetObjects(ArquiteturaDasTravas.Produto)
            .Select(static tipo => tipo.FullName)];
}
