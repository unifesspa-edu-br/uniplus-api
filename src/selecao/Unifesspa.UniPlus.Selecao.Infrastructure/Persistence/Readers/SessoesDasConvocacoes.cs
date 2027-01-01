namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

internal sealed class SessoesDasConvocacoes(UniPlusDbContext contexto) : ISessoesDasConvocacoes
{
    public async Task<IReadOnlyList<SessaoDaConvocacao>> LerAsync(Guid processoId, IReadOnlyCollection<Guid> convocacaoIds,
        DateTimeOffset instante, CancellationToken cancellationToken) =>
        await (from participante in ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao)
               join sessao in contexto.SessoesDaBanca.AsNoTracking() on participante.SessaoId equals sessao.Id
               join par in AvaliacaoNaBanca.Todas(contexto) on participante.AvaliacaoId equals par.AvaliacaoId
               where sessao.ProcessoSeletivoId == processoId && sessao.IniciaEm > instante
                   && sessao.Forma == FormaDaSessao.Videoconferencia && convocacaoIds.Contains(par.Encaminhamento.ConvocacaoId)
               select new SessaoDaConvocacao(par.Encaminhamento.ConvocacaoId, sessao)).ToListAsync(cancellationToken).ConfigureAwait(false);
}
