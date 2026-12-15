namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Se a pessoa que entra como substituta já atua, no período da substituição, em outra banca paralela. Duas bancas são
/// paralelas quando são do mesmo lugar (a mesma fase ou a mesma etapa), do mesmo tipo e da mesma competência. Atuar é ser
/// titular vigente de outra banca paralela ou substituir nela.
/// </summary>
internal static class AtuacaoEmBancaParalela
{
    /// <summary>Uma banca com o lugar, o tipo e as modalidades que atende, lidos da configuração publicada.</summary>
    internal sealed record BancaResolvida(Guid BancaId, Guid FaseId, Guid? EtapaId, TipoDeBanca Tipo, FiltroDeModalidades Filtro);

    /// <summary>Um período em que a pessoa atua numa banca; sem fim, a atuação não tem data de término.</summary>
    internal sealed record Atuacao(BancaResolvida Banca, DateTimeOffset Inicio, DateTimeOffset? Fim);

    /// <summary>A banca da substituição e o que a pessoa substituta faz nas outras bancas.</summary>
    internal sealed record Contexto(BancaResolvida Atual, IReadOnlyList<Atuacao> EmOutrasBancas);

    internal static bool EstaNoPeriodo(Contexto contexto, PeriodoDaSubstituicao periodo)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(periodo);
        return contexto.EmOutrasBancas.Any(atuacao =>
            EhParalela(contexto.Atual, atuacao.Banca) && SobrepoeOPeriodo(atuacao, periodo));
    }

    private static bool EhParalela(BancaResolvida atual, BancaResolvida outra) =>
        outra.BancaId != atual.BancaId && outra.FaseId == atual.FaseId && outra.EtapaId == atual.EtapaId &&
        outra.Tipo == atual.Tipo && outra.Filtro.MesmaCompetencia(atual.Filtro);

    private static bool SobrepoeOPeriodo(Atuacao atuacao, PeriodoDaSubstituicao periodo) =>
        atuacao.Inicio < periodo.Fim && (atuacao.Fim is null || periodo.Inicio < atuacao.Fim);
}
