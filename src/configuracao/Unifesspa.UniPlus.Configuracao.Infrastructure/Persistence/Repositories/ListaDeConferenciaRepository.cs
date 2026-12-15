namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;

public sealed class ListaDeConferenciaRepository(UniPlusDbContext contexto) : IListaDeConferenciaRepository
{
    public Task<ListaDeConferencia?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken) =>
        contexto.ListasDeConferencia.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public Task<ListaDeConferencia?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken) =>
        contexto.ListasDeConferencia.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public async Task<(IReadOnlyList<ListaDeConferencia> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        string? afterSortKey, Guid? afterId, int limit, PaginationDirection direction, bool? ativo, CancellationToken cancellationToken)
    {
        IQueryable<ListaDeConferencia> consulta = contexto.ListasDeConferencia.AsNoTracking();
        if (ativo is { } situacao) consulta = consulta.Where(l => l.Ativo == situacao);
        OrderedKeysetPage<ListaDeConferencia> pagina = await CursorKeyset.ApplyAsync(consulta,
            CondicoesDoFiltro.De(ParteDoFiltro.De(ativo)), afterSortKey, afterId, limit, direction, cancellationToken).ConfigureAwait(false);
        return (pagina.Items, pagina.Previous, pagina.Next);
    }

    public async Task AdicionarAsync(ListaDeConferencia lista, CancellationToken cancellationToken) =>
        await contexto.ListasDeConferencia.AddAsync(lista, cancellationToken).ConfigureAwait(false);

    public Task<bool> CodigoExisteAsync(string codigo, CancellationToken cancellationToken) =>
        contexto.ListasDeConferencia.AsNoTracking().AnyAsync(l => l.Codigo == codigo, cancellationToken);
}
