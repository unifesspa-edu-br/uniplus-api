namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json.Nodes;

using AwesomeAssertions;

// A retificação compara essas listas por posição, mas os cadastros podem ter identificadores em outra ordem.
internal static class DocumentoNaOrdemDaVersaoPublicada
{
    internal static JsonObject Criar(JsonObject documento, JsonObject publicada)
    {
        JsonObject copia = documento.DeepClone().AsObject();
        Ordenar(copia["distribuicaoVagas"]!.AsArray(), publicada["distribuicaoVagas"]!.AsArray(), "ofertaCursoCodigo");
        Ordenar(copia["atendimento"]!["tiposDeficiencia"]!.AsArray(), publicada["atendimento"]!["tiposDeficiencia"]!.AsArray(), "tipoDeficienciaCodigo");
        ConferirDocumento(documento, copia);
        return copia;
    }

    private static void Ordenar(JsonArray itens, JsonArray publicados, string propriedade)
    {
        Dictionary<string, JsonNode> porCodigo = Indexar(itens, propriedade);
        Dictionary<string, JsonNode> publicadosPorCodigo = Indexar(publicados, propriedade);
        porCodigo.Keys.Should().BeEquivalentTo(publicadosPorCodigo.Keys);
        JsonNode[] ordenados = publicados.Select(item => porCodigo[Codigo(item, propriedade)]).ToArray();
        itens.Clear();
        foreach (JsonNode item in ordenados)
            itens.Add(item);
    }

    private static Dictionary<string, JsonNode> Indexar(JsonArray itens, string propriedade)
    {
        Dictionary<string, JsonNode> porCodigo = new(StringComparer.Ordinal);
        foreach (JsonNode? item in itens)
        {
            string codigo = Codigo(item, propriedade);
            porCodigo.TryAdd(codigo, item!).Should().BeTrue($"o código {codigo} deve aparecer uma única vez em {propriedade}");
        }
        return porCodigo;
    }

    private static string Codigo(JsonNode? item, string propriedade)
    {
        string? codigo = item?[propriedade]?.GetValue<string>();
        codigo.Should().NotBeNullOrWhiteSpace($"cada item deve informar {propriedade}");
        return codigo!;
    }

    private static void ConferirDocumento(JsonObject documento, JsonObject copia)
    {
        ConferirItens(documento["distribuicaoVagas"]!.AsArray(), copia["distribuicaoVagas"]!.AsArray(), "ofertaCursoCodigo");
        ConferirItens(documento["atendimento"]!["tiposDeficiencia"]!.AsArray(), copia["atendimento"]!["tiposDeficiencia"]!.AsArray(), "tipoDeficienciaCodigo");
        JsonObject comparacao = copia.DeepClone().AsObject();
        comparacao["distribuicaoVagas"] = documento["distribuicaoVagas"]!.DeepClone();
        comparacao["atendimento"]!["tiposDeficiencia"] = documento["atendimento"]!["tiposDeficiencia"]!.DeepClone();
        JsonNode.DeepEquals(documento, comparacao).Should().BeTrue("nenhum outro campo do documento deve mudar");
    }

    private static void ConferirItens(JsonArray originais, JsonArray copia, string propriedade)
    {
        Dictionary<string, JsonNode> esperados = Indexar(originais, propriedade);
        Dictionary<string, JsonNode> obtidos = Indexar(copia, propriedade);
        obtidos.Keys.Should().BeEquivalentTo(esperados.Keys);
        foreach ((string codigo, JsonNode item) in esperados)
            JsonNode.DeepEquals(item, obtidos[codigo]).Should().BeTrue($"o item {codigo} de {propriedade} deve manter seus valores");
    }
}
