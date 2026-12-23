namespace Unifesspa.UniPlus.Selecao.Application.Mappings;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class RotuloDaRegra
{
    internal static string? Obter(RegraCatalogo regra) => regra.Tipo switch
    {
        TipoRegra.RegraCalculo => Obter<RegraDeCalculoDaNota>(regra.Codigo),
        TipoRegra.RegraArredondamento => Obter<RegraDeArredondamentoDaNota>(regra.Codigo),
        TipoRegra.RegraEliminacao => Obter<RegraDeEliminacaoPorCalculo>(regra.Codigo),
        TipoRegra.RegraFada => Obter<RegraDoFada>(regra.Codigo),
        TipoRegra.CriterioDesempate => Obter<RegraDeDesempate>(regra.Codigo),
        TipoRegra.CriterioRemanejamento => Obter<CriterioDeRemanejamento>(regra.Codigo),
        TipoRegra.RegraOrdemAlocacao => DaOrdemDeAlocacao(regra),
        TipoRegra.RegraAjusteDistribuicaoVagas => Obter<RegraDeAjusteDaDistribuicaoDeVagas>(regra.Codigo),
        _ => ObterDaAvaliacaoOuDoRecurso(regra),
    };

    private static string? ObterDaAvaliacaoOuDoRecurso(RegraCatalogo regra) => regra.Tipo switch
    {
        TipoRegra.RegraElegibilidade => regra.Codigo == "RENDA-PER-CAPITA-LEI-12711" ? "Renda familiar por pessoa pela Lei 12.711" : null,
        TipoRegra.RegraDistribuicaoVagas => Obter<RegraDeDistribuicaoDeVagas>(regra.Codigo),
        TipoRegra.RegraProcedimentoRecurso => Obter<RegraDeProcedimentoDoRecurso>(regra.Codigo),
        TipoRegra.RegraPrazoRecurso => Obter<RegraDePrazoDoRecurso>(regra.Codigo),
        TipoRegra.ConvencaoContagemPrazo => Obter<ConvencaoDeContagemDoPrazo>(regra.Codigo),
        TipoRegra.RegraApuracaoAvaliacao => Obter<RegraDeApuracaoDaAvaliacao>(regra.Codigo),
        _ => ObterDoPreenchimento(regra),
    };

    private static string? ObterDoPreenchimento(RegraCatalogo regra) => regra.Tipo switch
    {
        TipoRegra.RegraOcupacaoVagas => Obter<RegraDeOcupacaoDasVagas>(regra.Codigo),
        TipoRegra.RegraQuadroRemanejamento => Obter<RegraDoQuadroDeRemanejamento>(regra.Codigo),
        TipoRegra.RegraMomentoRemanejamento => Obter<RegraDoMomentoDoRemanejamento>(regra.Codigo),
        _ => null,
    };

    // As versões desta regra diferem no que se faz com a vaga que sobra: só o código não deixaria escolher entre elas.
    private static string? DaOrdemDeAlocacao(RegraCatalogo regra) =>
        (CatalogoDe<RegraDeOrdemDeAlocacao>.TentarObter(regra.Codigo, out RegraDeOrdemDeAlocacao ordem) ? ordem : (RegraDeOrdemDeAlocacao?)null, regra.Versao) switch
        {
            (RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria, VersoesDasRegrasDoCatalogo.Primeira) => "Remanejamento antes da 2ª opção",
            (RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria, VersoesDasRegrasDoCatalogo.Segunda) => "2ª opção antes do remanejamento",
            _ => Obter<RegraDeOrdemDeAlocacao>(regra.Codigo),
        };

    private static string? Obter<T>(string codigo)
        where T : struct, Enum => CatalogoDe<T>.TentarObter(codigo, out T valor) ? valor.Rotulo() : null;
}
