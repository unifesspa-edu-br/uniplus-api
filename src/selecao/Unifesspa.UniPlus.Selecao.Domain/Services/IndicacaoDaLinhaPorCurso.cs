namespace Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record LinhaComValorNoCurso(int NumeroDaLinha, decimal ValorNaPrecisao, IReadOnlyDictionary<string, decimal> NotaPorArea);

public sealed record IndicacaoNoCurso(int? NumeroDaLinhaIndicada, MotivoDaIndicacaoDaNota Motivo, string? AreaQueDecidiu);

public static class IndicacaoDaLinhaPorCurso
{
    public static IndicacaoNoCurso Indicar(IReadOnlyList<LinhaComValorNoCurso> linhas, IReadOnlyList<string> areasDeDesempateEmOrdem)
    {
        ArgumentNullException.ThrowIfNull(linhas);
        ArgumentNullException.ThrowIfNull(areasDeDesempateEmOrdem);
        if (linhas.Count == 0)
            return new(null, MotivoDaIndicacaoDaNota.NenhumaLinhaConcorre, null);
        NotaEmComparacao[] notas = [.. linhas.Select(static linha => new NotaEmComparacao(linha.ValorNaPrecisao, linha.NotaPorArea))];
        ResultadoDaEscolhaDaNota escolha = EscolhaDaNotaMaisVantajosa.Escolher(notas, areasDeDesempateEmOrdem);
        int? numero = escolha.Restantes.Count == 1 ? linhas[escolha.Restantes[0]].NumeroDaLinha : null;
        return new(numero, MotivoDa(escolha.Decisao), escolha.AreaQueDecidiu);
    }

    private static MotivoDaIndicacaoDaNota MotivoDa(DecisaoDaEscolhaDaNota decisao) => decisao switch
    {
        DecisaoDaEscolhaDaNota.SoUmaNota => MotivoDaIndicacaoDaNota.SoUmaNota,
        DecisaoDaEscolhaDaNota.MaiorNota => MotivoDaIndicacaoDaNota.MaiorNota,
        DecisaoDaEscolhaDaNota.DesempatePorArea => MotivoDaIndicacaoDaNota.DesempatePorArea,
        DecisaoDaEscolhaDaNota.Empate => MotivoDaIndicacaoDaNota.Empate,
        _ => throw new InvalidOperationException("Decisão da escolha da nota desconhecida."),
    };
}
