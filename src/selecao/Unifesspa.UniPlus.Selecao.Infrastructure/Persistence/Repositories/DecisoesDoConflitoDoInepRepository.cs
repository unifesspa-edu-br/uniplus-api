namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

internal sealed class DecisoesDoConflitoDoInepRepository(UniPlusDbContext context) : IDecisoesDoConflitoDoInepRepository
{
    public async Task<(DecisaoDoConflitoDoInep Decisao, AvaliacaoDoConflito Avaliacao)?> ObterVigenteAsync(
        Guid ocorrenciaId, Guid ofertaCursoId, CancellationToken cancellationToken = default)
    {
        DecisaoEAvaliacao? resultado = await (from decisao in DecisoesVigentesDoConflitoDoInep.Consultar(context)
                                              join avaliacao in context.AvaliacoesDoConflito.AsNoTracking()
                                                  on new { decisao.LinhaDoConflitoId, decisao.OfertaCursoId }
                                                  equals new { avaliacao.LinhaDoConflitoId, avaliacao.OfertaCursoId }
                                              where decisao.OcorrenciaId == ocorrenciaId && decisao.OfertaCursoId == ofertaCursoId
                                              select new DecisaoEAvaliacao(decisao, avaliacao))
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return resultado is null ? null : (resultado.Decisao, resultado.Avaliacao);
    }

    private sealed record DecisaoEAvaliacao(DecisaoDoConflitoDoInep Decisao, AvaliacaoDoConflito Avaliacao);

    public void AdicionarAvaliacao(AvaliacaoDoConflito avaliacao)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        context.AvaliacoesDoConflito.Add(avaliacao);
    }

    public void Adicionar(DecisaoDoConflitoDoInep decisao)
    {
        ArgumentNullException.ThrowIfNull(decisao);
        context.DecisoesDoConflitoDoInep.Add(decisao);
    }
}
