namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// A única regra que diz qual registro de presença vale: o último da participação, desde que feito depois da última alteração da sessão.
/// Mudar a data, o horário ou o local deixa os registros anteriores só como histórico.
/// </summary>
public static class PresencaVigente
{
    /// <summary>Os registros vigentes, em memória ou no banco.</summary>
    /// <param name="todas">Todos os registros das participações envolvidas, e não só os últimos.</param>
    /// <param name="participacoes">As participações dos registros.</param>
    /// <param name="sessoes">As sessões das participações.</param>
    public static IQueryable<PresencaNaSessao> Entre(
        IQueryable<PresencaNaSessao> todas, IQueryable<ParticipanteDaSessao> participacoes, IQueryable<SessaoAgendada> sessoes) =>
        from presenca in todas
        join participacao in participacoes on presenca.ParticipacaoId equals participacao.Id
        join sessao in sessoes on participacao.SessaoId equals sessao.Id
        where presenca.NumeroDaAlteracao == sessao.NumeroDaUltimaAlteracao
            && !todas.Any(outra => outra.ParticipacaoId == presenca.ParticipacaoId && outra.Numero > presenca.Numero)
        select presenca;
}
