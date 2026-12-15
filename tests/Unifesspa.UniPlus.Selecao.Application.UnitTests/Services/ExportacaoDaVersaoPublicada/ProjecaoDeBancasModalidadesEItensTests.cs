namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

/// <summary>A exportação cita só chaves, códigos e textos: o identificador de origem e a marca de declaração ficam no conteúdo congelado.</summary>
public sealed class ProjecaoDeBancasModalidadesEItensTests
{
    private static JsonObject Exportar(string bancaJson)
    {
        JsonObject origem = JsonNode.Parse($$"""{ "bancas": [ {{bancaJson}} ] }""")!.AsObject();
        ProjecaoDeBancas.PrepararDaEtapa(origem);

        return origem["bancas"]![0]!.AsObject();
    }

    [Fact(DisplayName = "A banca que declarou as modalidades exporta só os códigos, em ordem, sem o identificador de origem nem a marca")]
    public void Banca_Declarada_SoCodigos()
    {
        JsonObject banca = Exportar("""{ "filtroDeModalidadesDeclarado": true, "modalidadesDaConvocacao": [ { "codigo": "AC", "origemId": "7c1a4b0e-0000-7000-8000-000000000001" }, { "codigo": "AC_PCD", "origemId": "7c1a4b0e-0000-7000-8000-000000000002" } ] }""");

        banca["modalidadesDaConvocacao"]!.AsArray().Select(static codigo => codigo!.GetValue<string>()).Should().Equal("AC", "AC_PCD");
        banca.ContainsKey("filtroDeModalidadesDeclarado").Should().BeFalse();
    }

    [Fact(DisplayName = "A preparação mantém a lista declarada, e omite o campo quando não declarado")]
    public void Banca_PreparacaoDasModalidades_RespeitaDeclaracao()
    {
        Exportar("""{ "filtroDeModalidadesDeclarado": true, "modalidadesDaConvocacao": [] }""")["modalidadesDaConvocacao"]!.AsArray().Should().BeEmpty();
        Exportar("""{ "filtroDeModalidadesDeclarado": false, "modalidadesDaConvocacao": [] }""").ContainsKey("modalidadesDaConvocacao").Should().BeFalse();
    }

    [Fact(DisplayName = "A versão antiga, sem os campos novos, sai sem eles")]
    public void VersaoAntiga_SemCamposNovos()
    {
        JsonObject banca = Exportar("""{ "chave": "banca_1" }""");

        banca.ContainsKey("modalidadesDaConvocacao").Should().BeFalse();
        banca.ContainsKey("itensDeConferencia").Should().BeFalse();
    }

    [Fact(DisplayName = "Cada item exporta chave e texto")]
    public void Itens_ChaveETexto()
    {
        JsonObject banca = Exportar("""
            { "itensDeConferencia": [
              { "chave": "a", "texto": "Primeiro." },
              { "chave": "b", "texto": "Segundo." }
            ] }
            """);

        JsonArray itens = banca["itensDeConferencia"]!.AsArray();
        itens[0]!.AsObject().Select(static par => par.Key).Should().BeEquivalentTo("chave", "texto");
        itens[1]!.AsObject().Select(static par => par.Key).Should().BeEquivalentTo("chave", "texto");
        itens[1]!["texto"]!.GetValue<string>().Should().Be("Segundo.");
    }

    [Fact]
    public void Itens_Preparacao_PreservaCondicoesParaLimpezaFinal()
    {
        JsonObject banca = Exportar("""
            { "itensDeConferencia": [
              { "chave": "a", "texto": "A", "condicoes": null },
              { "chave": "b", "texto": "B", "condicoes": [] },
              { "chave": "c", "texto": "C" }
            ] }
            """);
        JsonArray itens = banca["itensDeConferencia"]!.AsArray();
        itens[0]!.AsObject().ContainsKey("condicoes").Should().BeTrue();
        itens[0]!["condicoes"].Should().BeNull();
        itens[1]!["condicoes"]!.AsArray().Should().BeEmpty();
        itens[2]!.AsObject().ContainsKey("condicoes").Should().BeFalse();
    }
}
