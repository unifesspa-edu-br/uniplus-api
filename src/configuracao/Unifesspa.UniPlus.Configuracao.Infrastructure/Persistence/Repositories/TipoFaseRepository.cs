namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class TipoFaseRepository : ITipoFaseRepository
{
    private readonly UniPlusDbContext _dbContext;

    public TipoFaseRepository(UniPlusDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public Task<TipoFase?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return _dbContext.TiposFase
            .FirstOrDefaultAsync(f => f.Id == id, cancellationToken);
    }

    public Task<TipoFase?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken)
    {
        return _dbContext.TiposFase
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == id, cancellationToken);
    }

    public async Task<(IReadOnlyList<TipoFase> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        string? afterSortKey,
        Guid? afterId,
        int limit,
        PaginationDirection direction,
        CancellationToken cancellationToken)
    {
        // Keyset bidirecional (ADR-0089): ordenação por Id (Guid v7, ADR-0026/0032).
        OrderedKeysetPage<TipoFase> page = await CursorKeyset
            .ApplyAsync(_dbContext.TiposFase.AsNoTracking(), CondicoesDoFiltro.Nenhuma, afterSortKey, afterId, limit, direction, cancellationToken)
            .ConfigureAwait(false);

        return (page.Items, page.Previous, page.Next);
    }

    public async Task AdicionarAsync(TipoFase fase, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fase);
        await _dbContext.TiposFase.AddAsync(fase, cancellationToken).ConfigureAwait(false);
    }

    public void Remover(TipoFase fase)
    {
        ArgumentNullException.ThrowIfNull(fase);
        _dbContext.TiposFase.Remove(fase);
    }

    public Task<bool> CodigoExisteEntreVivosAsync(
        string codigo,
        Guid? excluirId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(codigo);

        // Um código fora do formato nunca tem fase viva — evita query desnecessária
        // e garante que a comparação use o valor canônico normalizado (Trim).
        // Case-sensitive (default do Postgres) — alinhado ao índice único.
        Result<CodigoFase> codigoResult = CodigoFase.Criar(codigo);
        if (codigoResult.IsFailure)
        {
            return Task.FromResult(false);
        }

        return CodigoExisteEntreVivosAsync(codigoResult.Value!, excluirId, cancellationToken);
    }

    private Task<bool> CodigoExisteEntreVivosAsync(CodigoFase codigoVo, Guid? excluirId, CancellationToken cancellationToken) =>
        _dbContext.TiposFase
            .AsNoTracking()
            .Where(f => excluirId == null || f.Id != excluirId)
            .AnyAsync(f => f.Codigo == codigoVo, cancellationToken);
}
