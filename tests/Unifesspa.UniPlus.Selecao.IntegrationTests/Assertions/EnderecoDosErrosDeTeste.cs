namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Assertions;

using System.Text.Json;

using AwesomeAssertions;

internal static class EnderecoDosErrosDeTeste
{
    internal static void ConferirCadaItem(JsonElement itens)
    {
        JsonElement[] erros = [.. itens.EnumerateArray()];

        // Sem item não há o que conferir, e a conferência passaria sem provar nada.
        erros.Should().NotBeEmpty();
        erros.Should().AllSatisfy(static erro => erro.GetProperty("type").GetString()
            .Should().StartWith("https://").And.EndWith($"/{erro.GetProperty("code").GetString()}"));
    }
}
