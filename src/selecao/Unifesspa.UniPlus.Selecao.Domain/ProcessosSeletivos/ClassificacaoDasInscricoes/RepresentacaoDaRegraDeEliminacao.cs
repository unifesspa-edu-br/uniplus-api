namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class RepresentacaoDaRegraDeEliminacao
{
    private const int CasasDoMinimoDaRegra = 28;

    internal static JsonObject De(EliminacaoAtingida eliminacao) => De(eliminacao.Regra.Codigo, eliminacao.Regra.Versao, eliminacao.Parametros);

    internal static JsonObject De(string codigo, string versao, ParametrosRegraEliminacao parametros) => new()
    {
        ["regra"] = codigo,
        ["versao"] = versao,
        ["parametros"] = Parametros(parametros),
    };

    private static JsonObject Parametros(ParametrosRegraEliminacao parametros) => parametros switch
    {
        ParametrosEliminacaoPorNotaMinimaNaEtapa nota => new() { ["notaMinima"] = Minimo(nota.NotaMinima) },
        ParametrosEliminacaoPorCorteEmAreaDoEnem corte => new() { ["area"] = corte.AreaCodigo, ["minimo"] = Minimo(corte.Minimo) },
        ParametrosEliminacaoPorAusenciaNaEtapa or ParametrosEliminacaoPorZeroEmAreaDoEnem or ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem => [],
        _ => throw new InvalidOperationException("A regra de eliminação tem parâmetros que o resumo não conhece."),
    };

    private static string Minimo(decimal minimo) => HashCanonicalComputer.SerializeDecimalCanonical(minimo, CasasDoMinimoDaRegra);
}
