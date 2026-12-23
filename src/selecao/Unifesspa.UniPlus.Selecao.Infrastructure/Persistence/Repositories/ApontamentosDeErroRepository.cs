namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class ApontamentosDeErroRepository(UniPlusDbContext context) : IApontamentosDeErroRepository
{
    public Task<int> ContarSemEncerramentoAsync(Guid calculoId, CancellationToken ct) => SemEncerramento(calculoId).CountAsync(ct);

    public async Task<IReadOnlyList<ErroApontadoNoCalculo>> ListarSemEncerramentoAsync(Guid calculoId, PessoaNoCurso? pessoa, CancellationToken ct)
    {
        Guid? inscricaoId = pessoa?.InscricaoId;
        Guid? ofertaId = pessoa?.OfertaCursoOrigemId;
        return await SemEncerramento(calculoId)
            .Where(a => a.InscricaoId == inscricaoId && a.OfertaCursoOrigemId == ofertaId)
            .ToListAsync(ct).ConfigureAwait(false);
    }

    public void Adicionar(ErroApontadoNoCalculo apontamento)
    {
        ArgumentNullException.ThrowIfNull(apontamento);
        context.ErrosApontadosNoCalculo.Add(apontamento);
    }

    // Ainda não há como encerrar um apontamento: todos os do cálculo estão sem encerramento.
    private IQueryable<ErroApontadoNoCalculo> SemEncerramento(Guid calculoId) =>
        context.ErrosApontadosNoCalculo.AsNoTracking().Where(a => a.CalculoId == calculoId);
}
