namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class AssinantesDaFaseNoModeloTests
{
    private static IProperty Propriedade => ModeloDaSelecao.Propriedade(typeof(FaseCronograma), "Assinantes");

    [Fact]
    public void Conversor_ListaLiteral_ConservaOrdemERepeticao()
    {
        ValueConverter conversor = Propriedade.GetValueConverter()!;
        string[] valores = [" conta-b ", "conta-a", " conta-b "];
        object valor = conversor.ConvertFromProvider(valores)!;
        ((string[])conversor.ConvertToProvider(valor)!).Should().Equal(valores);
        conversor.ConvertFromProvider(Array.Empty<string>()).Should().BeNull();
        Propriedade.GetColumnType().Should().Be("text[]");
        Propriedade.IsNullable.Should().BeTrue();
    }

    [Fact]
    public void Comparador_Listas_DeveCompararConteudoEOrdem()
    {
        ValueConverter conversor = Propriedade.GetValueConverter()!;
        ValueComparer comparador = Propriedade.GetValueComparer()!;
        object a = conversor.ConvertFromProvider(new[] { "conta-a", "conta-b" })!;
        object igual = conversor.ConvertFromProvider(new[] { "conta-a", "conta-b" })!;
        object invertida = conversor.ConvertFromProvider(new[] { "conta-b", "conta-a" })!;
        comparador.Equals(a, igual).Should().BeTrue();
        comparador.GetHashCode(a).Should().Be(comparador.GetHashCode(igual));
        comparador.Equals(a, invertida).Should().BeFalse();
        comparador.Equals(a, comparador.Snapshot(a)).Should().BeTrue();
    }
}
