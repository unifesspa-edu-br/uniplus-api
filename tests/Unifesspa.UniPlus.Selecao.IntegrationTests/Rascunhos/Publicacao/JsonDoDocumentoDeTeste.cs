namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Text.Json.Nodes;

internal static class JsonDoDocumentoDeTeste
{
    internal static JsonObject ObterOuCriarObjeto(this JsonObject objeto, string propriedade) =>
        (objeto[propriedade] ??= new JsonObject()).AsObject();

    internal static JsonArray ObterOuCriarLista(this JsonObject objeto, string propriedade) =>
        (objeto[propriedade] ??= new JsonArray()).AsArray();
}
