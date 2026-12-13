namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

public sealed class ProjecaoDosCamposDaBancaTests
{
    [Fact]
    public void PrepararDaEtapa_ComposicaoDeclarada_PreservaFaixaEVice()
    {
        JsonObject origem = JsonNode.Parse("""
            { "bancas": [{ "regraDeDeliberacao": { "faixaDeIntegrantes": { "minimo": 1, "maximo": 100 }, "temVicePresidente": true } }] }
            """)!.AsObject();
        ProjecaoDeBancas.PrepararDaEtapa(origem);

        JsonNode regra = origem["bancas"]![0]!["regraDeDeliberacao"]!;
        regra["faixaDeIntegrantes"]!["minimo"]!.GetValue<int>().Should().Be(1);
        regra["faixaDeIntegrantes"]!["maximo"]!.GetValue<int>().Should().Be(100);
        regra["temVicePresidente"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public void Preparar_ComposicaoAntiga_NaoAcrescentaCamposOpcionais()
    {
        JsonObject origem = JsonNode.Parse("""
            { "bancas": [{ "regraDeDeliberacao": { "integrantes": 3 } }] }
            """)!.AsObject();

        ProjecaoDeBancas.PrepararDaEtapa(origem);

        JsonObject regra = origem["bancas"]![0]!["regraDeDeliberacao"]!.AsObject();
        regra["integrantes"]!.GetValue<int>().Should().Be(3);
        regra.ContainsKey("faixaDeIntegrantes").Should().BeFalse();
        regra.ContainsKey("temVicePresidente").Should().BeFalse();
    }
}
