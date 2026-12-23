namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class PublicacoesDoCalculoRepository(UniPlusDbContext context) : IPublicacoesDoCalculoRepository
{
    public void Adicionar(PublicacaoDoCalculo publicacao)
    {
        ArgumentNullException.ThrowIfNull(publicacao);
        context.PublicacoesDoCalculo.Add(publicacao);
    }

    public Task<PublicacaoDoCalculo?> ObterDoAtoAsync(Guid atoId, CancellationToken cancellationToken = default) =>
        context.PublicacoesDoCalculo.AsNoTracking().SingleOrDefaultAsync(publicacao => publicacao.AtoDoProcessoId == atoId, cancellationToken);
}
