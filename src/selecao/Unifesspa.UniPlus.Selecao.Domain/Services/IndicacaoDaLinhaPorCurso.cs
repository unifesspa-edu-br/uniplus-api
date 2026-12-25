namespace Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record LinhaComValorNoCurso(int NumeroDaLinha, decimal ValorNaPrecisao, IReadOnlyDictionary<string, decimal> NotaPorArea, bool TemNotas = true);

/// <param name="LinhasRestantes">Os números das linhas que nenhuma comparação separou: só a indicada, ou todas as empatadas.</param>
public sealed record IndicacaoNoCurso(int? NumeroDaLinhaIndicada, MotivoDaIndicacaoDaNota Motivo, string? AreaQueDecidiu, IReadOnlyList<int> LinhasRestantes);

public static class IndicacaoDaLinhaPorCurso
{
    public static IndicacaoNoCurso Indicar(IReadOnlyList<LinhaComValorNoCurso> linhas, IReadOnlyList<string> areasDeDesempateEmOrdem)
    {
        ArgumentNullException.ThrowIfNull(linhas);
        ArgumentNullException.ThrowIfNull(areasDeDesempateEmOrdem);
        if (linhas.Count == 0)
            return new(null, MotivoDaIndicacaoDaNota.NenhumaLinhaConcorre, null, []);
        LinhaComValorNoCurso[] comNotas = [.. linhas.Where(static linha => linha.TemNotas)];
        if (comNotas.Length == 1 && linhas.Count > 1)
            return new(comNotas[0].NumeroDaLinha, MotivoDaIndicacaoDaNota.SoUmaNota, null, [comNotas[0].NumeroDaLinha]);
        NotaEmComparacao[] notas = [.. linhas.Select(static linha => new NotaEmComparacao(linha.ValorNaPrecisao, linha.NotaPorArea))];
        ResultadoDaEscolhaDaNota escolha = EscolhaDaNotaMaisVantajosa.Escolher(notas, areasDeDesempateEmOrdem);
        int[] restantes = [.. escolha.Restantes.Select(indice => linhas[indice].NumeroDaLinha)];
        return new(restantes.Length == 1 ? restantes[0] : null, escolha.Decisao, escolha.AreaQueDecidiu, restantes);
    }

}
