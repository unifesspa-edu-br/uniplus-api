namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using System.Text.Json.Nodes;

/// <summary>
/// Casa os itens de duas listas em que a ordem não conta, sem mudar nenhuma delas de lugar: primeiro os iguais, um a um, para
/// que a repetição também conte; depois os que têm a mesma identidade; o que sobra se casa na ordem em que está escrito.
/// </summary>
internal sealed class ComparacaoDeListaSemOrdem(JsonArray daBase, JsonArray enviada, IReadOnlyList<string> identidade)
{
    private readonly List<int> _daBaseSemPar = [.. Enumerable.Range(0, daBase.Count)];
    private readonly List<int> _enviadasSemPar = [.. Enumerable.Range(0, enviada.Count)];
    private readonly List<ParDeItens> _pares = [];

    /// <summary>Os pares, na ordem da lista enviada, seguidos dos itens da base que ninguém casou.</summary>
    /// <param name="iguais">Se o item da base e o enviado, nesta ordem de posições, não têm diferença alguma.</param>
    public IReadOnlyList<ParDeItens> Casar(Func<int, int, bool> iguais)
    {
        CasarQuando(iguais);
        if (identidade.Count > 0)
        {
            CasarQuando(TemAMesmaIdentidade);
        }

        CasarQuando(static (_, _) => true);
        return
        [
            .. _pares.Concat(_enviadasSemPar.Select(static posicao => new ParDeItens(null, posicao))).OrderBy(static par => par.Enviada),
            .. _daBaseSemPar.Select(static posicao => new ParDeItens(posicao, null)),
        ];
    }

    private void CasarQuando(Func<int, int, bool> casam)
    {
        foreach (int posicaoEnviada in _enviadasSemPar.ToArray())
        {
            int indice = _daBaseSemPar.FindIndex(posicaoDaBase => casam(posicaoDaBase, posicaoEnviada));
            if (indice < 0) continue;
            _pares.Add(new(_daBaseSemPar[indice], posicaoEnviada));
            _daBaseSemPar.RemoveAt(indice);
            _enviadasSemPar.Remove(posicaoEnviada);
        }
    }

    private bool TemAMesmaIdentidade(int posicaoDaBase, int posicaoEnviada) =>
        identidade.All(propriedade => JsonNode.DeepEquals(Valor(daBase[posicaoDaBase], propriedade), Valor(enviada[posicaoEnviada], propriedade)));

    private static JsonNode? Valor(JsonNode? item, string propriedade) => (item as JsonObject)?[propriedade];
}

/// <summary>Um item da versão base e o enviado que lhe corresponde, pelas posições; falta um dos lados no item a mais ou a menos.</summary>
internal sealed record ParDeItens(int? DaBase, int? Enviada);
