namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class EncaminhamentosDaConvocacaoRepository(UniPlusDbContext context) : IEncaminhamentosDaConvocacaoRepository
{
    public async Task AdicionarAsync(EncaminhamentoDaConvocacao encaminhamento, AvaliacaoDaConvocacao avaliacao, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(encaminhamento);
        ArgumentNullException.ThrowIfNull(avaliacao);
        await context.EncaminhamentosDaConvocacao.AddAsync(encaminhamento, cancellationToken).ConfigureAwait(false);
        await context.AvaliacoesDaConvocacao.AddAsync(avaliacao, cancellationToken).ConfigureAwait(false);
    }
}
