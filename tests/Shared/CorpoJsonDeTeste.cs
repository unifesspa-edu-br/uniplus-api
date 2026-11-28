namespace Unifesspa.UniPlus.Testes.Compartilhado;

using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>
/// O corpo de um pedido como JSON, para o teste tirar um campo ou torná-lo nulo e ler o pedido como a API lê: o caminho do
/// campo tem as chaves separadas por ponto e a posição de uma lista entre colchetes, como em <c>itens[0].regras.exibicao</c>.
/// </summary>
public static class CorpoJsonDeTeste
{
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web);

    /// <summary>O pedido lido do corpo, sem o campo do caminho (ausente).</summary>
    public static TPedido LerSem<TPedido>(string corpo, string caminho) => Ler<TPedido>(corpo, caminho, nulo: false);

    /// <summary>O pedido lido do corpo, com o campo do caminho nulo.</summary>
    public static TPedido LerComNulo<TPedido>(string corpo, string caminho) => Ler<TPedido>(corpo, caminho, nulo: true);

    /// <summary>O pedido válido, escrito como JSON e lido de volta sem o campo do caminho (ausente).</summary>
    public static TPedido LerSem<TPedido>(TPedido valido, string caminho) => LerSem<TPedido>(Escrever(valido), caminho);

    /// <summary>O pedido válido, escrito como JSON e lido de volta com o campo do caminho nulo.</summary>
    public static TPedido LerComNulo<TPedido>(TPedido valido, string caminho) => LerComNulo<TPedido>(Escrever(valido), caminho);

    /// <summary>O pedido lido do corpo como veio, sem alterar nada.</summary>
    public static TPedido Ler<TPedido>(string corpo)
    {
        ArgumentNullException.ThrowIfNull(corpo);

        return JsonSerializer.Deserialize<TPedido>(corpo, Opcoes)!;
    }

    private static string Escrever<TPedido>(TPedido valido) => JsonSerializer.Serialize(valido, Opcoes);

    private static TPedido Ler<TPedido>(string corpo, string caminho, bool nulo)
    {
        ArgumentNullException.ThrowIfNull(corpo);
        ArgumentException.ThrowIfNullOrWhiteSpace(caminho);

        JsonNode raiz = JsonNode.Parse(corpo)!;
        string[] chaves = caminho.Split('.');
        Alterar(chaves[..^1].Aggregate(raiz, Descer).AsObject(), chaves[^1], nulo);

        return raiz.Deserialize<TPedido>(Opcoes)!;
    }

    private static void Alterar(JsonObject dono, string chave, bool nulo)
    {
        if (nulo)
        {
            dono[chave] = null;
        }
        else
        {
            dono.Remove(chave);
        }
    }

    private static JsonNode Descer(JsonNode no, string passo)
    {
        int abre = passo.IndexOf('[', StringComparison.Ordinal);
        if (abre < 0)
        {
            return no[passo]!;
        }

        int posicao = int.Parse(passo[(abre + 1)..^1], System.Globalization.CultureInfo.InvariantCulture);
        return no[passo[..abre]]![posicao]!;
    }
}
