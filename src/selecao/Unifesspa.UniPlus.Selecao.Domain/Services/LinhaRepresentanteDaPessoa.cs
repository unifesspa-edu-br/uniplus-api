namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class LinhaRepresentanteDaPessoa
{
    public static LinhaDoConflito Escolher(IReadOnlyList<LinhaDoConflito> linhasEmpatadas)
    {
        ArgumentNullException.ThrowIfNull(linhasEmpatadas);
        LinhaDoConflito escolhida = linhasEmpatadas[0];
        foreach (LinhaDoConflito linha in linhasEmpatadas)
            if (Comparar(linha, escolhida) > 0) escolhida = linha;
        return escolhida;
    }

    private static int Comparar(LinhaDoConflito primeira, LinhaDoConflito segunda)
    {
        foreach (string area in AreaDoEnem.Todas)
        {
            decimal? notaPrimeira = primeira.Notas.FirstOrDefault(n => n.AreaCodigo == area)?.Nota;
            decimal? notaSegunda = segunda.Notas.FirstOrDefault(n => n.AreaCodigo == area)?.Nota;
            int comparacao = Nullable.Compare(notaPrimeira, notaSegunda);
            if (comparacao != 0) return comparacao;
        }
        return CompararSituacoes(primeira, segunda);
    }

    private static int CompararSituacoes(LinhaDoConflito primeira, LinhaDoConflito segunda)
    {
        foreach (string area in AreaDoEnem.Todas)
        {
            bool presentePrimeira = primeira.Notas.Any(n => n.AreaCodigo == area && n.Situacao == SituacaoDaProvaNoEnem.Presente);
            bool presenteSegunda = segunda.Notas.Any(n => n.AreaCodigo == area && n.Situacao == SituacaoDaProvaNoEnem.Presente);
            int comparacao = presentePrimeira.CompareTo(presenteSegunda);
            if (comparacao != 0) return comparacao;
        }
        return 0;
    }
}
