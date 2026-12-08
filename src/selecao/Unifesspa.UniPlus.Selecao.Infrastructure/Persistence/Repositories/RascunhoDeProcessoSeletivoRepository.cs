namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Domain.Entities;
using Domain.Interfaces;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;

/// <summary>
/// Público de propósito: o codegen do Wolverine não instancia um
/// concreto <c>internal</c> sob <c>ServiceLocationPolicy.NotAllowed</c> sem o opt-in da ADR-0098.
/// </summary>
public sealed class RascunhoDeProcessoSeletivoRepository : IRascunhoDeProcessoSeletivoRepository
{
    private static readonly Expression<Func<RascunhoDeProcessoSeletivo, ResumoDoRascunhoDeProcessoSeletivo>> ProjecaoDoResumo = r =>
        new ResumoDoRascunhoDeProcessoSeletivo
        {
            Id = r.Id,
            Nome = r.Nome,
            UnidadeAdministradoraOrigemId = r.UnidadeAdministradoraOrigemId,
            Revisao = r.Revisao,
            UltimaGravacaoEm = r.UpdatedAt ?? r.CreatedAt,
        };

    private readonly UniPlusDbContext _context;
    private readonly BloqueioDeLinhaComEsperaLimitada _bloqueio;

    public RascunhoDeProcessoSeletivoRepository(UniPlusDbContext context, IOptions<TravaDoProcessoOptions> opcoes)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(opcoes);

        _context = context;
        _bloqueio = new BloqueioDeLinhaComEsperaLimitada(context, opcoes.Value);
    }

    public async Task<(IReadOnlyList<ResumoDoRascunhoDeProcessoSeletivo> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        string? afterSortKey, Guid? afterId, int limit, PaginationDirection direction,
        IReadOnlyCollection<Guid> unidades, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(unidades);
        IQueryable<ResumoDoRascunhoDeProcessoSeletivo> consulta = _context.RascunhosDeProcessosSeletivos.AsNoTracking()
            .Where(r => unidades.Contains(r.UnidadeAdministradoraOrigemId))
            .Select(ProjecaoDoResumo);
        OrderedKeysetPage<ResumoDoRascunhoDeProcessoSeletivo> pagina = await CursorKeyset
            .ApplyAsync(consulta, CondicoesDoFiltro.De(ParteDoFiltro.Conjunto(unidades)), afterSortKey, afterId, limit, direction, cancellationToken)
            .ConfigureAwait(false);
        return (pagina.Items, pagina.Previous, pagina.Next);
    }

    public Task<RascunhoDeProcessoSeletivo?> ObterAsync(Guid id, CancellationToken cancellationToken = default) =>
        _context.RascunhosDeProcessosSeletivos
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<RascunhoDeProcessoSeletivo?> ObterParaMutacaoAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.RascunhoExclusivo, id, cancellationToken).ConfigureAwait(false);

        return await _context.RascunhosDeProcessosSeletivos
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> BloquearCompartilhadoAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.RascunhoCompartilhado, id, cancellationToken).ConfigureAwait(false);

        return await _context.RascunhosDeProcessosSeletivos
            .AsNoTracking()
            .AnyAsync(r => r.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task AdicionarAsync(RascunhoDeProcessoSeletivo rascunho, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rascunho);
        await _context.RascunhosDeProcessosSeletivos.AddAsync(rascunho, cancellationToken).ConfigureAwait(false);
    }

    public void Remover(RascunhoDeProcessoSeletivo rascunho)
    {
        ArgumentNullException.ThrowIfNull(rascunho);
        _context.RascunhosDeProcessosSeletivos.Remove(rascunho);
    }
}
