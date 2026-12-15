namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

public sealed class CatalogoDeFinalidadesDeEmailTests
{
    [Fact]
    public void Construtor_ModulosDistintos_ReuneFinalidades()
    {
        CatalogoDeFinalidadesDeEmail catalogo = new([new ModuloA(["a", "a"]), new ModuloB(["b", "A"])]);
        catalogo.Todas.Should().BeEquivalentTo("a", "b", "A");
        catalogo.Reconhece("a").Should().BeTrue();
        catalogo.Reconhece("B").Should().BeFalse();
    }

    [Fact]
    public void Construtor_UniaoVazia_Recusa()
    {
        Action criar = () => _ = new CatalogoDeFinalidadesDeEmail([new ModuloA([])]);
        criar.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Construtor_FinalidadeEmBranco_RecusaSemExporCodigo(string? codigo)
    {
        Action criar = () => _ = new CatalogoDeFinalidadesDeEmail([new ModuloA([codigo!])]);
        criar.Should().Throw<InvalidOperationException>().Which.Message.Should().Be("Finalidade de e-mail em branco no módulo ModuloA.");
    }

    [Fact]
    public void Construtor_FinalidadeEmDoisModulos_RecusaSemExporCodigo()
    {
        Action criar = () => _ = new CatalogoDeFinalidadesDeEmail([new ModuloA(["a"]), new ModuloB(["a"])]);
        criar.Should().Throw<InvalidOperationException>().Which.Message.Should().Be("Finalidade de e-mail repetida no módulo ModuloB.");
    }

    [Fact]
    public void Reconhece_FinalidadeNula_DevolveFalso()
    {
        FinalidadesDeEmailDeTeste.Catalogo.Reconhece(null).Should().BeFalse();
    }

    private sealed class ModuloA(IReadOnlyCollection<string> finalidades) : IFinalidadesDeEmailDoModulo
    {
        public IReadOnlyCollection<string> Finalidades => finalidades;
    }

    private sealed class ModuloB(IReadOnlyCollection<string> finalidades) : IFinalidadesDeEmailDoModulo
    {
        public IReadOnlyCollection<string> Finalidades => finalidades;
    }
}
