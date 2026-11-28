namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class FatoCandidatoRepository : IFatoCandidatoRepository
{
    private readonly UniPlusDbContext _dbContext;

    public FatoCandidatoRepository(UniPlusDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public Task<FatoCandidato?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken) =>
        _dbContext.FatosCandidato.Include(f => f.ValoresDominioDeclarados).FirstOrDefaultAsync(f => f.Id == id, cancellationToken);

    public Task<FatoCandidato?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken) =>
        _dbContext.FatosCandidato.AsNoTracking().Include(f => f.ValoresDominioDeclarados)
            .FirstOrDefaultAsync(f => f.Id == id, cancellationToken);

    public async Task<(IReadOnlyList<FatoCandidato> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        string? afterSortKey,
        Guid? afterId, int limit, PaginationDirection direction, OrigemFato? origem, bool? ativo, CancellationToken cancellationToken)
    {
        IQueryable<FatoCandidato> consulta = _dbContext.FatosCandidato.AsNoTracking().Include(f => f.ValoresDominioDeclarados);
        OrderedKeysetPage<FatoCandidato> page = await CursorKeyset
            .ApplyAsync(Filtrar(consulta, origem, ativo), CondicoesDoFiltro.De(ParteDoFiltro.De(origem), ParteDoFiltro.De(ativo)), afterSortKey, afterId, limit, direction, cancellationToken)
            .ConfigureAwait(false);
        return (page.Items, page.Previous, page.Next);
    }

    private static IQueryable<FatoCandidato> Filtrar(IQueryable<FatoCandidato> consulta, OrigemFato? origem, bool? ativo)
    {
        IQueryable<FatoCandidato> porOrigem = origem is { } origemFiltro ? consulta.Where(f => f.Origem == origemFiltro) : consulta;
        return ativo is { } ativoFiltro ? porOrigem.Where(f => f.Ativo == ativoFiltro) : porOrigem;
    }

    public async Task AdicionarAsync(FatoCandidato fato, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fato);
        await _dbContext.FatosCandidato.AddAsync(fato, cancellationToken).ConfigureAwait(false);
    }

    public Task<bool> CodigoExisteAsync(string codigo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        return _dbContext.FatosCandidato.AsNoTracking().AnyAsync(f => f.Codigo == codigo, cancellationToken);
    }

    public async Task<IReadOnlyList<FatoCandidato>> ListarTodosAsync(CancellationToken cancellationToken) =>
        await _dbContext.FatosCandidato.AsNoTracking().Include(f => f.ValoresDominioDeclarados)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyDictionary<string, QuantidadeDeValores>> ListarQuantidadesPorCodigoAsync(
        IReadOnlyCollection<string> codigos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        return await _dbContext.FatosCandidato
            .AsNoTracking()
            .Where(f => codigos.Contains(f.Codigo))
            .Select(static f => new { f.Codigo, f.Cardinalidade })
            .ToDictionaryAsync(static f => f.Codigo, static f => f.Cardinalidade, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<FatoCandidato>> ListarPendentesPorIdAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await _dbContext.FatosCandidato
            .Where(f => ids.Contains(f.Id) && f.Aprovacao.Situacao == SituacaoDaAprovacao.Pendente)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<FatoCandidato>> ListarSemProtecaoAprovadaAsync(CancellationToken cancellationToken) =>
        await _dbContext.FatosCandidato
            .AsNoTracking()
            .Where(f => f.Aprovacao.Situacao != SituacaoDaAprovacao.Aprovada)
            .OrderBy(f => f.Codigo)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task TravarRegrasPadraoParaEscritaAsync(CancellationToken cancellationToken) =>
        _dbContext.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(hashtext('configuracao.regras_padrao_fato'));",
            cancellationToken);
}
