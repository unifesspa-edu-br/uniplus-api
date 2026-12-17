namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class ComprovacaoDoRetornoDaParte
{
    public static bool CabeNaParte(int cpfsDistintosNoArquivo, int pessoasDaParte) =>
        cpfsDistintosNoArquivo <= pessoasDaParte;

    public static int QuantosNaoPertencemAParte(
        IReadOnlyCollection<IndiceCegoDoCpf> indicesDistintosDoArquivo, IReadOnlyCollection<IndiceCegoDoCpf> indicesDaParte)
    {
        ArgumentNullException.ThrowIfNull(indicesDistintosDoArquivo);
        ArgumentNullException.ThrowIfNull(indicesDaParte);
        HashSet<IndiceCegoDoCpf> indices = [.. indicesDaParte];
        return indicesDistintosDoArquivo.Count(indice => !indices.Contains(indice));
    }
}
