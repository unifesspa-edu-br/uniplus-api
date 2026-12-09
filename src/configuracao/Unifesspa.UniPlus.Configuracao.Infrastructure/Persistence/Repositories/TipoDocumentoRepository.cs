namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;

public sealed class TipoDocumentoRepository : ITipoDocumentoRepository
{
    private readonly UniPlusDbContext _dbContext;

    public TipoDocumentoRepository(UniPlusDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public Task<TipoDocumento?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return _dbContext.TiposDocumento
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    public Task<TipoDocumento?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken)
    {
        return _dbContext.TiposDocumento
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    public async Task<(IReadOnlyList<TipoDocumento> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        TermoDeBusca? busca,
        string? categoria,
        string? afterSortKey,
        Guid? afterId,
        int limit,
        PaginationDirection direction,
        CancellationToken cancellationToken)
    {
        string? termo = NormalizacaoTextual.PrepararTermoDeBusca(busca);
        IQueryable<TipoDocumento> consulta = Filtrar(_dbContext.TiposDocumento.AsNoTracking(), termo, categoria);
        CondicoesDoFiltro condicoes = CondicoesDoFiltro.De(ParteDoFiltro.De(termo), ParteDoFiltro.De(categoria));
        OrderedKeysetPage<TipoDocumento> page = await CursorKeyset
            .ApplyAsync(consulta, condicoes, afterSortKey, afterId, limit, direction, cancellationToken)
            .ConfigureAwait(false);

        return (page.Items, page.Previous, page.Next);
    }

    private static IQueryable<TipoDocumento> Filtrar(IQueryable<TipoDocumento> consulta, string? termo, string? categoria)
    {
        if (categoria is not null)
        {
            consulta = consulta.Where(t => t.Categoria == categoria);
        }

        if (termo is not null)
        {
            string padrao = "%" + termo + "%";
            consulta = consulta.Where(t => EF.Functions.ILike(FuncoesDaPlataforma.NormalizarParaComparacao(t.Nome), padrao, NormalizacaoTextual.CaractereDeEscape)
                || EF.Functions.ILike(FuncoesDaPlataforma.NormalizarParaComparacao((string)(object)t.Codigo), padrao, NormalizacaoTextual.CaractereDeEscape));
        }

        return consulta;
    }

    public async Task AdicionarAsync(TipoDocumento tipo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tipo);
        await _dbContext.TiposDocumento.AddAsync(tipo, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<TipoDocumento>> ListarPendentesPorIdAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await _dbContext.TiposDocumento
            .Where(t => ids.Contains(t.Id) && t.Aprovacao.Situacao == SituacaoDaAprovacao.Pendente)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<TipoDocumento>> ListarSemProtecaoAprovadaAsync(CancellationToken cancellationToken) =>
        await _dbContext.TiposDocumento
            .AsNoTracking()
            .Where(t => t.Aprovacao.Situacao != SituacaoDaAprovacao.Aprovada)
            .OrderBy(t => t.Codigo)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public void Remover(TipoDocumento tipo)
    {
        ArgumentNullException.ThrowIfNull(tipo);
        _dbContext.TiposDocumento.Remove(tipo);
    }

    public Task<bool> CodigoExisteEntreVivosAsync(
        CodigoTipoDocumento codigo,
        Guid? excluirId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(codigo);

        // Comparação entre value objects: o conversor traduz para varchar e a
        // comparação é case-sensitive (default do Postgres), alinhada ao índice único.
        // `t.Codigo.Valor` não teria tradução e cairia em avaliação no cliente.
        return _dbContext.TiposDocumento
            .AsNoTracking()
            .Where(t => excluirId == null || t.Id != excluirId)
            .AnyAsync(t => t.Codigo == codigo, cancellationToken);
    }
}
