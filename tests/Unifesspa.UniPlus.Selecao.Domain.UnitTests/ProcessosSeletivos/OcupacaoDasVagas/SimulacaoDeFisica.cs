namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static OfertasDeTeste;

/// <summary>O quadro de 40 vagas e os 150 candidatos fictícios da simulação de Física, na ordem de ocupação decidida pelo CEPS em 21/12/2026.</summary>
internal static class SimulacaoDeFisica
{
    private static readonly string[] CotasDaLei = ["LB_PPI", "LB_Q", "LB_PCD", "LB_EP", "LI_PPI", "LI_Q", "LI_PCD", "LI_EP"];

    private static readonly Dictionary<char, string> ModalidadesDoGrupo = new()
    {
        ['A'] = "AC AC_PCD LI_EP LI_PCD",
        ['B'] = "AC LB_EP LB_PPI LI_EP LI_PPI",
        ['C'] = "AC LI_EP LI_PPI",
        ['D'] = "AC",
        ['E'] = "AC LB_EP LI_EP",
        ['F'] = "AC LB_EP LB_Q LI_EP LI_Q",
        ['G'] = "AC AC_PCD LB_EP LB_PCD LI_EP LI_PCD",
        ['H'] = "AC LI_EP LI_Q",
        ['I'] = "AC AC_PCD",
        ['J'] = "AC LI_EP",
    };

    /// <summary>O grupo de modalidades de cada candidato, do primeiro ao último da classificação.</summary>
    private const string Classificacao =
        "ABBCBDEADDCCECCFBBECBDCECDDGCBEHGCIIDBDJJBDBJDAFJH"
        + "CCADBACBDHFJDBFIGDBHFEJJBDHCBGDDACGBJEDJADFADDDCBD"
        + "DCHAJDDEEDJJEDEICDEDHDEDJCDBDFJIHBBDDEDJCEECBFJBJE";

    /// <summary>As modalidades de cada candidato, separadas por espaço, do primeiro ao último da classificação.</summary>
    internal static string[] Pessoas => [.. Classificacao.Select(static grupo => ModalidadesDoGrupo[grupo])];

    internal static VagasDeclaradas Quadro() => Vagas(new("AC", 15), Cota("LI_EP", 1), Cota("LI_PCD", 1), Cota("LI_Q", 0), Cota("LI_PPI", 9),
        Cota("LB_EP", 1), Cota("LB_PCD", 1), Cota("LB_Q", 1), Cota("LB_PPI", 9), new("AC_PCD", 2, "AC"));

    private static Linha Cota(string codigo, int vagas) => new(codigo, vagas, [.. CotasDaLei.Where(outra => outra != codigo), "AC"]);
}
