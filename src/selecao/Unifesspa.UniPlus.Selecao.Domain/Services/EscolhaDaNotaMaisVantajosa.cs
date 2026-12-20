namespace Unifesspa.UniPlus.Selecao.Domain.Services;

public static class EscolhaDaNotaMaisVantajosa
{
    public static ResultadoDaEscolhaDaNota Escolher(IReadOnlyList<NotaEmComparacao> notas, IReadOnlyList<string> areasDeDesempateEmOrdem)
    {
        ArgumentNullException.ThrowIfNull(notas);
        ArgumentNullException.ThrowIfNull(areasDeDesempateEmOrdem);
        if (notas.Count == 0)
            throw new ArgumentException("Informe ao menos uma nota.", nameof(notas));
        if (notas.Count == 1)
            return new([0], MotivoDaIndicacaoDaNota.SoUmaNota, null);
        decimal maior = notas.Max(static nota => nota.NotaNaPrecisao);
        List<int> restantes = [.. Enumerable.Range(0, notas.Count).Where(indice => notas[indice].NotaNaPrecisao == maior)];
        if (restantes.Count == 1)
            return new(restantes, MotivoDaIndicacaoDaNota.MaiorNota, null);
        return Desempatar(notas, areasDeDesempateEmOrdem, restantes);
    }

    private static ResultadoDaEscolhaDaNota Desempatar(
        IReadOnlyList<NotaEmComparacao> notas, IReadOnlyList<string> areas, List<int> restantes)
    {
        foreach (string area in areas)
        {
            decimal? maior = restantes.Max(indice => NotaDaArea(notas[indice], area));
            restantes = [.. restantes.Where(indice => NotaDaArea(notas[indice], area) == maior)];
            if (restantes.Count == 1)
                return new(restantes, MotivoDaIndicacaoDaNota.DesempatePorArea, area);
        }
        return new(restantes, MotivoDaIndicacaoDaNota.Empate, null);
    }

    private static decimal? NotaDaArea(NotaEmComparacao nota, string area) =>
        nota.NotaPorArea.TryGetValue(area, out decimal valor) ? valor : null;
}
