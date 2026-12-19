namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;

using ValueObjects;

internal static class EliminacoesNaEtapa
{
    internal static bool NotaMinima(ParametrosEliminacaoPorNotaMinimaNaEtapa parametros, AvaliacaoParaEliminacao avaliacao) =>
        avaliacao.Etapas.Any(etapa => etapa.EtapaId == parametros.EtapaId && etapa.NotaNaPrecisaoDoEdital < parametros.NotaMinima);

    internal static bool Ausencia(ParametrosEliminacaoPorAusenciaNaEtapa parametros, AvaliacaoParaEliminacao avaliacao) =>
        avaliacao.Etapas.Any(etapa => etapa.EtapaId == parametros.EtapaId && etapa.Faltou);
}
