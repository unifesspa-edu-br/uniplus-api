namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

public sealed class NormalizacaoParaCompararTests
{
    [Fact]
    public void ParaComparar_VaziosAninhados_RetiraPropriedadesEPreservaElementos()
    {
        FormaDoNo forma = FormaDeTeste.Documento();
        JsonObject documento = JsonNode.Parse("""{ "cronograma": { "fases": [] }, "etapas": [ { "nome": null, "itens": [] }, {} ], "nome": "" }""")!.AsObject();

        new NormalizacaoDoDocumento(forma).ParaComparar(documento);

        documento.ContainsKey("cronograma").Should().BeFalse();
        documento["etapas"]!.AsArray().Select(static item => item!.ToJsonString()).Should().Equal("{}", "{}");
        documento["nome"]!.GetValue<string>().Should().BeEmpty();
    }

    [Theory]
    [InlineData("2026-01-02T12:30:00.1Z", "2026-01-02T12:30:00.100000Z")]
    [InlineData("2026-01-02T12:30:00.12Z", "2026-01-02T12:30:00.120000Z")]
    [InlineData("2026-01-02T12:30:00.123Z", "2026-01-02T12:30:00.123000Z")]
    [InlineData("2026-01-02T12:30:00.1234Z", "2026-01-02T12:30:00.123400Z")]
    [InlineData("2026-01-02T12:30:00.12345Z", "2026-01-02T12:30:00.123450Z")]
    [InlineData("2026-01-02T12:30:00.123456Z", "2026-01-02T12:30:00.123456Z")]
    [InlineData("2026-01-02T12:30:00.1234567Z", "2026-01-02T12:30:00.123456Z")]
    [InlineData("2026-01-02T15:30:00+03:00", "2026-01-02T12:30:00.000000Z")]
    [InlineData("não é instante", "não é instante")]
    [InlineData("2026-01-02", "2026-01-02")]
    public void ParaComparar_Instante_UniformizaQuandoValido(string entrada, string esperado)
    {
        FormaDoNo instante = new([], ["string"], false, null, static () => new Dictionary<string, FormaDoNo>(), static () => null) { Instante = true };
        FormaDoNo forma = FormaDeTeste.Objeto(new() { ["data"] = instante, ["texto"] = FormaDeTeste.Valor() });
        JsonObject documento = new() { ["data"] = entrada, ["texto"] = entrada };

        new NormalizacaoDoDocumento(forma).ParaComparar(documento);

        documento["data"]!.GetValue<string>().Should().Be(esperado);
        documento["texto"]!.GetValue<string>().Should().Be(entrada);
    }
}
