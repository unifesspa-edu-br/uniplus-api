namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Contracts;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;

public sealed class TipoFaseLidaPelaSelecaoTests
{
    [Fact(DisplayName = "O contrato congelado do tipo de fase que a Seleção lê não carrega a unidade sugerida")]
    public void Snapshot_NaoCarregaAUnidadeSugerida()
    {
        TipoFaseSnapshot snapshot = new(Guid.CreateVersion7(), "INSCRICAO", true, false, true, false, false, "NO_EDITAL");

        using JsonDocument json = JsonDocument.Parse(JsonSerializer.Serialize(snapshot, JsonSerializerOptions.Web));

        json.RootElement.EnumerateObject().Select(static p => p.Name).Should().BeEquivalentTo(
            ["origemId", "codigo", "agrupaEtapas", "permitePedidoDeReenvio", "coletaInscricao", "coletaSolicitacaoIsencao", "organizadaEmChamadas", "origemData"],
            "a Seleção resolve a unidade responsável no cadastro e nunca lê a sugestão copiada no tipo de fase; campo novo exige decisão");
    }
}
