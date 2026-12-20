namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

internal sealed class DecisoesDoConflitoDoInepRepository(UniPlusDbContext context) : IDecisoesDoConflitoDoInepRepository
{
    public Task<DecisaoDoConflitoDoInep?> ObterVigenteAsync(
        Guid ocorrenciaId, Guid ofertaCursoId, CancellationToken cancellationToken = default) =>
        DecisoesVigentesDoConflitoDoInep.Consultar(context)
            .SingleOrDefaultAsync(d => d.OcorrenciaId == ocorrenciaId && d.OfertaCursoId == ofertaCursoId, cancellationToken);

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
