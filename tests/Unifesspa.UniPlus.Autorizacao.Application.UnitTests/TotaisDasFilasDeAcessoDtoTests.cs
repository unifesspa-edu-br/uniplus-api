namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Application.Queries.FilasDeAcesso;

public sealed class TotaisDasFilasDeAcessoDtoTests
{
    private static readonly JsonSerializerOptions OpcoesJson = new(JsonSerializerDefaults.Web);

    [Fact(DisplayName = "O total zero é serializado como número e ausência de acesso como nulo")]
    public void Totais_ZeroEAusenciaDeAcesso_SerializaSemAmbiguidade()
    {
        string json = JsonSerializer.Serialize(
            new TotaisDasFilasDeAcessoDto(0, null, null), OpcoesJson);
        using JsonDocument corpo = JsonDocument.Parse(json);

        corpo.RootElement.GetProperty("providencias").GetInt64().Should().Be(0);
        corpo.RootElement.GetProperty("gestaoDeAcessos").ValueKind.Should().Be(JsonValueKind.Null);
        corpo.RootElement.GetProperty("representanteDoControlador").ValueKind.Should().Be(JsonValueKind.Null);
    }
}
