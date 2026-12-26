namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A única regra que diz quais participações valem: as que nenhuma outra sucedeu.</summary>
public static class ParticipacaoVigente
{
    /// <summary>
    /// As participações vigentes, em memória ou no banco. <paramref name="todas"/> precisa trazer todas as participações das
    /// avaliações envolvidas, e não só as de uma sessão: a sucessora costuma estar em outra.
    /// </summary>
    public static IQueryable<ParticipanteDaSessao> Entre(IQueryable<ParticipanteDaSessao> todas) =>
        todas.Where(participacao => !todas.Any(outra => outra.ParticipacaoAnteriorId == participacao.Id));
}
