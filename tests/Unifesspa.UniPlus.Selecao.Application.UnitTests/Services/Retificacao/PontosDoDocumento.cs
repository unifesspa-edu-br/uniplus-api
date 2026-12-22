namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

/// <summary>Os pontos que o esquema deixa o arquivo escrever, e onde cada um está escrito num documento.</summary>
internal static class PontosDoDocumento
{
    /// <summary>O caminho de cada lista do esquema, com <c>*</c> no lugar da posição.</summary>
    internal static string[] Listas(FormaDoNo forma) =>
        [.. Todos(forma, string.Empty).Where(static ponto => ponto.Forma.Itens is not null).Select(static ponto => ponto.Caminho).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>O caminho de cada propriedade do esquema.</summary>
    internal static string[] Propriedades(FormaDoNo forma) =>
        [.. Todos(forma, string.Empty).Select(static ponto => ponto.Caminho).Where(static caminho => caminho.Length > 0 && !caminho.EndsWith('*')).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>Os ponteiros do documento que estão no caminho dado.</summary>
    internal static IEnumerable<string> Em(JsonNode documento, string caminho) =>
        Ponteiros(documento, string.Empty).Where(ponteiro => ListasSemPosicaoNoRegistro.CaminhoDe(ponteiro) == caminho);

    // A regra de comprovação contém a si mesma: um caminho já visitado não é percorrido de novo.
    private static List<(string Caminho, FormaDoNo Forma)> Todos(FormaDoNo raiz, string inicio)
    {
        List<(string Caminho, FormaDoNo Forma)> pontos = [];
        HashSet<string> visitados = new(StringComparer.Ordinal);
        Stack<(string Caminho, FormaDoNo Forma)> aVisitar = new([(inicio, raiz)]);
        while (aVisitar.TryPop(out (string Caminho, FormaDoNo Forma) ponto))
        {
            if (ponto.Forma.SomenteLeitura || !visitados.Add(ponto.Caminho)) continue;
            pontos.Add(ponto);
            foreach ((string Caminho, FormaDoNo Forma) filho in Filhos(ponto.Caminho, ponto.Forma)) aVisitar.Push(filho);
        }

        return pontos;
    }

    private static IEnumerable<(string Caminho, FormaDoNo Forma)> Filhos(string caminho, FormaDoNo forma) =>
    [
        .. forma.Propriedades.Select(propriedade => (ListasSemPosicaoNoRegistro.CaminhoDe($"{caminho}/{propriedade.Key}"), propriedade.Value)),
        .. forma.Itens is null ? [] : ((string, FormaDoNo)[])[(ListasSemPosicaoNoRegistro.CaminhoDe($"{caminho}/*"), forma.Itens)],
    ];

    private static IEnumerable<string> Ponteiros(JsonNode? no, string ponteiro) => no switch
    {
        JsonObject objeto => [ponteiro, .. objeto.SelectMany(propriedade => Ponteiros(propriedade.Value, $"{ponteiro}/{propriedade.Key}"))],
        JsonArray lista => [ponteiro, .. lista.SelectMany((item, posicao) => Ponteiros(item, $"{ponteiro}/{posicao}"))],
        _ => [ponteiro],
    };
}
