namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os itens de conferência da banca, na ordem da lista: cada um com a chave, o texto e o mesmo filtro de modalidades da banca. A banca
/// sem itens leva a lista vazia.
/// </summary>
internal static class ItensDeConferenciaNoEnvelope
{
    internal const string Chave = "itensDeConferencia";

    private static readonly string[] ChavesDoItem = ["chave", "texto", .. FiltroDeModalidadesNoEnvelope.Chaves];

    internal static void Escrever(JsonObject banca, IEnumerable<ItemDeConferencia> itens) =>
        banca[Chave] = new JsonArray([.. itens.OrderBy(static item => item.Posicao).Select(static item => (JsonNode)EscreverItem(item))]);

    internal static IReadOnlyList<ItemDeConferencia> Ler(LeitorEnvelope leitor, JsonObject banca, string path)
    {
        JsonArray array = leitor.Array(banca, Chave, path);
        List<ItemDeConferencia> itens = [];
        for (int indice = 0; !leitor.Falhou && indice < array.Count; indice++)
        {
            itens.Add(LerItem(leitor, leitor.ItemObjeto(array, indice, $"{path}.{Chave}"), $"{path}.{Chave}[{indice}]", indice + 1));
        }

        if (!leitor.Falhou)
        {
            ChavesNoEnvelope.ExigirUnicas(leitor, itens.Select(static item => item.Chave), $"{path}.{Chave}");
        }

        return leitor.Falhou ? [] : itens;
    }

    private static JsonObject EscreverItem(ItemDeConferencia item)
    {
        JsonObject objeto = new() { ["chave"] = item.Chave.Valor, ["texto"] = HashCanonicalComputer.NormalizeNfc(item.Texto) };
        FiltroDeModalidadesNoEnvelope.Escrever(objeto, item.FiltroDeModalidadesDeclarado, item.ModalidadesDaConvocacao);

        return objeto;
    }

    private static ItemDeConferencia LerItem(LeitorEnvelope leitor, JsonObject objeto, string path, int posicao)
    {
        leitor.ExigirChaves(objeto, path, ChavesDoItem);
        ChaveLocal chave = ChavesNoEnvelope.Ler(leitor, objeto, path);
        string texto = leitor.TextoNaoVazio(objeto, "texto", path, LimitesDoEnvelope.TextoDoItemDeConferencia);
        FiltroDeModalidadesLido filtro = FiltroDeModalidadesNoEnvelope.Ler(leitor, objeto, path);

        return leitor.Falhou ? null! : ItemDeConferencia.Criar(chave, texto, posicao, filtro.Declaradas);
    }
}
