namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class LeituraDasDatasDeReferenciaTests
{
    [Theory]
    [InlineData("\"31/01/2026\"")]
    [InlineData("null")]
    public void Ler_DataInvalida_RecusaEnvelope(string data)
    {
        JsonObject payload = JsonNode.Parse($$$"""{"documentosExigidos":{"datasDeReferenciaDosDados":[{"dado":"FAIXA_ETARIA","data":{{{data}}},"faseDeOrigemId":null}]}}""")!.AsObject();
        LeitorEnvelope leitor = new();

        LeituraDasDatasDeReferencia.Ler(leitor, payload);

        leitor.Falhou.Should().BeTrue();
    }
}
