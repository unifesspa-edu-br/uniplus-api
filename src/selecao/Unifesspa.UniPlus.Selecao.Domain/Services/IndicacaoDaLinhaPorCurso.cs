namespace Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record LinhaComValorNoCurso(int NumeroDaLinha, decimal ValorNaPrecisao, IReadOnlyDictionary<string, decimal> NotaPorArea, bool TemNotas = true);

public sealed record IndicacaoNoCurso(int? NumeroDaLinhaIndicada, MotivoDaIndicacaoDaNota Motivo, string? AreaQueDecidiu, IReadOnlyList<int> NumerosDasLinhasEmpatadas);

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
            return new(comNotas[0].NumeroDaLinha, MotivoDaIndicacaoDaNota.SoUmaNota, null, []);
        NotaEmComparacao[] notas = [.. linhas.Select(static linha => new NotaEmComparacao(linha.ValorNaPrecisao, linha.NotaPorArea))];
        ResultadoDaEscolhaDaNota escolha = EscolhaDaNotaMaisVantajosa.Escolher(notas, areasDeDesempateEmOrdem);
        int? numero = escolha.Restantes.Count == 1 ? linhas[escolha.Restantes[0]].NumeroDaLinha : null;
        return new(numero, escolha.Decisao, escolha.AreaQueDecidiu, escolha.Decisao == MotivoDaIndicacaoDaNota.Empate
            ? [.. escolha.Restantes.Select(indice => linhas[indice].NumeroDaLinha)] : []);
    }

}
