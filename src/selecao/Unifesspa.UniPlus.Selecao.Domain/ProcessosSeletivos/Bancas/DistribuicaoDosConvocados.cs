namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Um convocado da lista da chamada e se ele passa por cada um dos lugares, na ordem deles.</summary>
internal sealed record ConvocadoADistribuir(int Posicao, string ModalidadeDeOrigem, IReadOnlyList<Ternario> PassaPorLugar);

/// <summary>
/// Escolhe as bancas de cada convocado: em cada lugar por que ele passa, uma banca de cada grupo entre as que atendem a
/// modalidade em que ele foi convocado. O mesmo pedido tem sempre a mesma resposta.
/// </summary>
internal static class DistribuicaoDosConvocados
{
    /// <returns>
    /// Na posição de cada convocado na lista recebida, as bancas dele; nulo quando falta banca que o atenda ou quando não há
    /// como saber se ele passa por algum lugar.
    /// </returns>
    internal static IReadOnlyList<IReadOnlyList<Guid>?> Distribuir(
        IReadOnlyList<LugarQueRecebeConvocados> lugares, IReadOnlyList<ConvocadoADistribuir> convocados)
    {
        IReadOnlyList<Dictionary<int, Guid>>[] escolhidas =
            [.. lugares.Select((lugar, posicao) => EscolherNoLugar(lugar, [.. convocados.Index().Where(item => item.Item.PassaPorLugar[posicao] == Ternario.Verdadeiro)]))];

        return [.. convocados.Select((convocado, indice) => BancasDo(convocado, indice, escolhidas))];
    }

    private static List<Guid>? BancasDo(ConvocadoADistribuir convocado, int indice, IReadOnlyList<Dictionary<int, Guid>>[] escolhidas)
    {
        if (convocado.PassaPorLugar.Contains(Ternario.Indeterminado)) return null;

        Dictionary<int, Guid>[] grupos = [.. escolhidas.Where((_, lugar) => convocado.PassaPorLugar[lugar] == Ternario.Verdadeiro).SelectMany(static doLugar => doLugar)];
        return grupos.All(grupo => grupo.ContainsKey(indice)) ? [.. grupos.Select(grupo => grupo[indice])] : null;
    }

    private static IReadOnlyList<Dictionary<int, Guid>> EscolherNoLugar(
        LugarQueRecebeConvocados lugar, IReadOnlyList<(int Indice, ConvocadoADistribuir Convocado)> convocados) =>
        [.. lugar.Grupos.Select(grupo => convocados
            .GroupBy(item => new BancasIguais([.. grupo.Where(banca => banca.Modalidades.Atende(item.Convocado.ModalidadeDeOrigem)).Select(static banca => banca.Id)]))
            .Where(static porBancas => porBancas.Key.Ids.Count > 0)
            .SelectMany(static porBancas => Alternar(porBancas.Key, porBancas))
            .ToDictionary(static escolha => escolha.Indice, static escolha => escolha.Banca))];

    /// <summary>
    /// A regra da alternância entre bancas iguais, que só existe aqui: uma banca por vez, na ordem do edital, para os
    /// convocados pela posição na lista e, no empate, pela ordem de entrada.
    /// </summary>
    private static IEnumerable<(int Indice, Guid Banca)> Alternar(BancasIguais bancas, IEnumerable<(int Indice, ConvocadoADistribuir Convocado)> convocados) =>
        convocados.OrderBy(static item => item.Convocado.Posicao).ThenBy(static item => item.Indice)
            .Select((item, vez) => (item.Indice, bancas.Ids[vez % bancas.Ids.Count]));

    /// <summary>As bancas de um grupo que atendem a mesma modalidade, na ordem do edital: o contador da alternância é um por conjunto delas.</summary>
    private sealed record BancasIguais(IReadOnlyList<Guid> Ids)
    {
        public bool Equals(BancasIguais? outras) => outras is not null && Ids.SequenceEqual(outras.Ids);

        public override int GetHashCode()
        {
            HashCode hash = new();
            foreach (Guid id in Ids) hash.Add(id);
            return hash.ToHashCode();
        }
    }
}
