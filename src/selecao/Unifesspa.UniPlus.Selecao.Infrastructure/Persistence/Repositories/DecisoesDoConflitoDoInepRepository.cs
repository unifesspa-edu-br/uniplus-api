namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class DecisoesDoConflitoDoInepRepository(UniPlusDbContext context) : IDecisoesDoConflitoDoInepRepository
{
    public async Task<(DecisaoDoConflitoDoInep Decisao, AvaliacaoDoConflito Avaliacao)?> ObterVigenteAsync(
        Guid ocorrenciaId, Guid ofertaCursoId, CancellationToken cancellationToken = default)
    {
        DbSet<DecisaoDoConflitoDoInep> decisoes = context.DecisoesDoConflitoDoInep;
        var resultado = await (from decisao in decisoes.AsNoTracking()
                               join avaliacao in context.AvaliacoesDoConflito.AsNoTracking()
                                   on new { decisao.LinhaDoConflitoId, decisao.OfertaCursoId }
                                   equals new { avaliacao.LinhaDoConflitoId, avaliacao.OfertaCursoId }
                               where decisao.OcorrenciaId == ocorrenciaId && decisao.OfertaCursoId == ofertaCursoId
                                   && !decisoes.Any(substituta => substituta.SubstituiId == decisao.Id)
                               select new { Decisao = decisao, Avaliacao = avaliacao })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return resultado is null ? null : (resultado.Decisao, resultado.Avaliacao);
    }

    public void Adicionar(DecisaoDoConflitoDoInep decisao)
    {
        ArgumentNullException.ThrowIfNull(decisao);
        context.DecisoesDoConflitoDoInep.Add(decisao);
    }
}
