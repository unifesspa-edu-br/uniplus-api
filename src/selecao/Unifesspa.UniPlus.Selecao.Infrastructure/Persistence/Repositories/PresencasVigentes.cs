namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Os registros de presença que valem, para compor as consultas da agenda.</summary>
internal static class PresencasVigentes
{
    internal static IQueryable<PresencaNaSessao> Todas(UniPlusDbContext contexto) =>
        PresencaVigente.Entre(contexto.PresencasNaSessao, contexto.ParticipantesDaSessao, contexto.SessoesDaBanca);

    internal static IQueryable<PresencaNaSessao> Faltas(UniPlusDbContext contexto) =>
        Todas(contexto).Where(presenca => presenca.Situacao == SituacaoDaPresenca.Falta);
}
