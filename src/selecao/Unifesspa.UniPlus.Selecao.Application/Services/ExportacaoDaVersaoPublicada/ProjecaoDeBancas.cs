namespace Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

internal static class ProjecaoDeBancas
{
    public static void PrepararDaFase(JsonObject origem) => Preparar(origem, "bancasRequeridas", PrepararBancaDaFase);

    public static void PrepararDaEtapa(JsonObject origem) => Preparar(origem, "bancas", PrepararBanca);

    private static void Preparar(JsonObject origem, string campo, Func<JsonObject, JsonNode> preparar)
    {
        if (origem[campo] is JsonArray bancas)
        {
            origem[campo] = new JsonArray([.. bancas.OfType<JsonObject>().Select(preparar)]);
        }
    }

    private static JsonNode PrepararBancaDaFase(JsonObject banca)
    {
        JsonObject copia = PrepararBanca(banca);
        if (banca["candidatosAtendidos"] is JsonArray candidatos)
        {
            if (candidatos.OfType<JsonObject>().All(candidato => candidato["codigo"] is not null))
            {
                copia["categoriasDocumentoCodigos"] = Valores(candidatos, "codigo");
            }
            if (candidatos.OfType<JsonObject>().All(candidato => candidato["nome"] is not null))
            {
                copia["categoriasDocumentoNomes"] = Valores(candidatos, "nome");
            }
        }
        return copia;
    }

    private static JsonObject PrepararBanca(JsonObject banca)
    {
        JsonObject copia = (JsonObject)banca.DeepClone();
        ProjecaoDeParte.Transferir(copia, "tipoBancaCodigo", banca["codigo"]);
        ProjecaoDeParte.Transferir(copia, "tipoBancaNome", banca["nome"]);
        ProjecaoDeParte.Transferir(copia, "consequenciaDaAusenciaRotulo", banca["contexto"]?["consequenciaDaAusenciaRotulo"]);
        ProjecaoDeParte.Transferir(copia, "formaDeAtribuicaoAosAvaliadoresRotulo", banca["contexto"]?["formaDeAtribuicaoAosAvaliadoresRotulo"]);
        PrepararModalidades(banca, copia);
        PrepararItens(banca, copia);
        DeclaracoesDaBancaNaExportacao.Aninhar(copia, banca);
        return copia;
    }

    // O documento cita só o código das modalidades da convocação, e só quando a banca declarou o filtro; o identificador de origem
    // e a marca de declaração ficam no conteúdo congelado, e a versão antiga, que não os tem, sai sem o campo.
    private static void PrepararModalidades(JsonObject banca, JsonObject copia)
    {
        copia.Remove("filtroDeModalidadesDeclarado");
        copia.Remove("modalidadesDaConvocacao");
        if (banca["filtroDeModalidadesDeclarado"] is JsonValue marca && marca.TryGetValue(out bool declarado) && declarado
            && banca["modalidadesDaConvocacao"] is JsonArray modalidades)
        {
            copia["modalidadesDaConvocacao"] = Valores(modalidades, "codigo");
        }
    }

    // Cada item de conferência sai com a chave, o texto e, só quando declarou o filtro, os códigos das modalidades, como na banca.
    // A banca sem itens sai sem o campo: lista vazia e lista omitida valem o mesmo.
    private static void PrepararItens(JsonObject banca, JsonObject copia)
    {
        if (banca["itensDeConferencia"] is JsonArray { Count: 0 })
        {
            copia.Remove("itensDeConferencia");
        }
        else if (banca["itensDeConferencia"] is JsonArray itens)
        {
            copia["itensDeConferencia"] = new JsonArray([.. itens.OfType<JsonObject>().Select(static item =>
            {
                JsonObject itemCopia = (JsonObject)item.DeepClone();
                PrepararModalidades(item, itemCopia);
                return (JsonNode)itemCopia;
            })]);
        }
    }

    private static JsonArray Valores(JsonArray candidatos, string campo) =>
        new([.. candidatos.OfType<JsonObject>().Select(candidato => candidato[campo]?.DeepClone())]);
}
