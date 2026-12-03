namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.DTOs;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;

public sealed class InscricaoListaDeEsperaRequestTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"ofertaCursoListaDeEsperaId\":null}")]
    public void Desserializar_CampoAusenteOuNulo_DeixaSemIndicacao(string json)
    {
        InscricaoRequest request = JsonSerializer.Deserialize<InscricaoRequest>(json, JsonSerializerOptions.Web)!;

        request.OfertaCursoListaDeEsperaId.Should().BeNull();
    }
}
