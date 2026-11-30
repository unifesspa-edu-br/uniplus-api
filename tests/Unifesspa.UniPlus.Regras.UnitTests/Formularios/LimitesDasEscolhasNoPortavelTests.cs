namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;

public sealed class LimitesDasEscolhasNoPortavelTests
{
    [Theory]
    [InlineData(1, 2)]
    [InlineData(0, null)]
    public void ItemPortavel_ComLimites_PreservaNoJson(int minimo, int? maximo)
    {
        ItemPortavel item = new("EDICOES_DO_ENEM", null, ["2024", "2025"])
        {
            QuantidadeMinimaDeEscolhas = minimo,
            QuantidadeMaximaDeEscolhas = maximo,
        };
        JsonSerializerOptions opcoes = new(JsonSerializerDefaults.Web);

        ItemPortavel relido = JsonSerializer.Deserialize<ItemPortavel>(JsonSerializer.Serialize(item, opcoes), opcoes)!;

        relido.Oferta.Should().Equal("2024", "2025");
        relido.QuantidadeMinimaDeEscolhas.Should().Be(minimo);
        relido.QuantidadeMaximaDeEscolhas.Should().Be(maximo);
    }
}
