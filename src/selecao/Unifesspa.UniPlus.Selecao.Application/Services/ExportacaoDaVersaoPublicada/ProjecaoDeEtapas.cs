namespace Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

internal static class ProjecaoDeEtapas
{
    public static JsonNode? Projetar(JsonObject congelado, FormaDoNo formaDaParte, ChavesDoDocumentoCongelado chaves)
    {
        if (congelado["etapas"] is not JsonArray etapas)
        {
            return null;
        }
        return new JsonArray([.. etapas.OfType<JsonObject>().OrderBy(etapa => etapa["ordem"]?.GetValue<int>())
            .Select(etapa => (JsonNode)CopiaPeloEsquema.Copiar(Preparar(etapa, congelado, chaves), formaDaParte.Itens!))]);
    }
    private static JsonObject Preparar(JsonObject etapa, JsonObject congelado, ChavesDoDocumentoCongelado chaves)
    {
        JsonObject origem = (JsonObject)etapa.DeepClone();
        ProjecaoDeParte.Transferir(origem, "tipoEtapaCodigo", etapa["tipoEtapa"]?["codigo"]);
        ProjecaoDeParte.Transferir(origem, "tipoEtapaNome", etapa["tipoEtapa"]?["nome"]);
        ProjecaoDeParte.Transferir(origem, "admiteConferencia", etapa["tipoEtapa"]?["admiteConferencia"]);
        TransferirUnidadeDasBancas(origem, etapa["unidadeDasBancas"]);
        if (etapa["faseCodigo"] is { } fase)
        {
            origem["faseChave"] = chaves.FasePeloCodigo(fase.ToString());
        }
        if (origem["condicaoDoPublico"] is null) origem.Remove("condicaoDoPublico");
        PrepararPartes(origem, congelado, chaves);
        return origem;
    }

    private static void TransferirUnidadeDasBancas(JsonObject origem, JsonNode? unidade)
    {
        ProjecaoDeParte.Transferir(origem, "unidadeDasBancasCodigo", unidade?["codigo"]);
        ProjecaoDeParte.Transferir(origem, "unidadeDasBancasNome", unidade?["nome"]);
        ProjecaoDeParte.Transferir(origem, "unidadeDasBancasSigla", unidade?["sigla"]);
    }

    private static void PrepararPartes(JsonObject origem, JsonObject congelado, ChavesDoDocumentoCongelado chaves)
    {
        ProjecaoDeBancas.PrepararDaEtapa(origem);
        ProjecaoDeRecursos.Preparar(origem, chaves);
        ProjecaoDePublicacoesPrevistas.Preparar(origem, congelado);
        Ordenar(origem, "itensDeAvaliacao");
        Ordenar(origem, "escalaDeAtendimento");
    }

    private static void Ordenar(JsonObject origem, string nome)
    {
        if (origem[nome] is JsonArray itens)
        {
            origem[nome] = new JsonArray([.. itens.OrderBy(item => item?["ordem"]?.GetValue<int>())
                .Select(item => item?.DeepClone())]);
        }
    }
}
