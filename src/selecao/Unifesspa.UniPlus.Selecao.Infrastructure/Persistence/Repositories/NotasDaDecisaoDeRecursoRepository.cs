namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public sealed class NotasDaDecisaoDeRecursoRepository(
    UniPlusDbContext contexto, IUniPlusEncryptionService cifra, IUniPlusBlindIndexService indice) : INotasDaDecisaoDeRecurso
{
    public Task<bool> JaProcessadaAsync(Guid decisaoId, CancellationToken cancellationToken) =>
        contexto.Set<DecisaoComNotaProcessada>().AnyAsync(p => p.DecisaoId == decisaoId, cancellationToken);

    public async Task<JulgamentoDeRecurso?> ObterJulgamentoAsync(Guid processoId, Guid julgamentoId, CancellationToken cancellationToken)
    {
        JulgamentoDeRecurso? julgamento = await contexto.JulgamentosDeRecurso.AsNoTracking()
            .Include(j => j.Decisao).Include(j => j.Propostas).ThenInclude(p => p.Notas)
            .AsSingleQuery().SingleOrDefaultAsync(j => j.ProcessoSeletivoId == processoId && j.Id == julgamentoId, cancellationToken)
            .ConfigureAwait(false);
        if (julgamento is not null)
            await new ResultadoGuardadoDoJulgamento(cifra, indice).RestaurarAsync(julgamento, cancellationToken).ConfigureAwait(false);
        return julgamento;
    }

    public void Adicionar(NotasDaDecisaoDeRecurso notas, DecisaoComNotaProcessada processada)
    {
        ArgumentNullException.ThrowIfNull(notas);
        ArgumentNullException.ThrowIfNull(processada);
        contexto.AvaliacoesDaEtapa.AddRange(notas.Avaliacoes);
        contexto.LancamentosDeNota.AddRange(notas.Lancamentos);
        contexto.Set<DecisaoComNotaProcessada>().Add(processada);
    }
}
