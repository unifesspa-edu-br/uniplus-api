namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.Services;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

public sealed class DocumentoAPublicarRepository : IDocumentoAPublicarRepository
{
    private readonly UniPlusDbContext _context;

    public DocumentoAPublicarRepository(UniPlusDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<DocumentoAPublicar?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.DocumentosAPublicar
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Guid?> ObterProcessoDoAssinadoAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.DocumentosAPublicar.AsNoTracking()
            .Where(d => d.Id == id && d.Finalidade == FinalidadeDoDocumento.ListaAssinada)
            .Select(d => (Guid?)d.ProcessoSeletivoId)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

    public async Task<DocumentoAPublicar?> ObterParaMutacaoAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.DocumentosAPublicar
            .FromSqlInterpolated($"SELECT * FROM selecao.documentos_a_publicar WHERE id = {id} FOR UPDATE")
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<DocumentoAPublicar>> ObterTodosAsync(CancellationToken cancellationToken = default)
    {
        return await _context.DocumentosAPublicar
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DocumentoAPublicar>> ListarPorProcessoAsync(
        Guid processoSeletivoId,
        FinalidadeDoDocumento? finalidade,
        Guid? faseId,
        CancellationToken cancellationToken = default)
    {
        return await _context.DocumentosAPublicar
            .AsNoTracking()
            .Where(d => d.ProcessoSeletivoId == processoSeletivoId && FinalidadesDeDocumento.DasRotasDeDocumentosAPublicar.Contains(d.Finalidade))
            .Where(d => finalidade == null || d.Finalidade == finalidade)
            .Where(d => faseId == null || d.FaseId == faseId)
            .OrderByDescending(d => d.CreatedAt)
            .ThenByDescending(d => d.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DocumentoAPublicar>> ListarAnexosNaoPublicadosAsync(
        Guid processoSeletivoId, CancellationToken cancellationToken = default)
    {
        IQueryable<Guid> citados = _context.Set<AtoDoProcesso>()
            .Where(a => a.ProcessoSeletivoId == processoSeletivoId)
            .DocumentosCitados();
        return await _context.DocumentosAPublicar
            .Where(d => d.ProcessoSeletivoId == processoSeletivoId && d.Finalidade == FinalidadeDoDocumento.AnexoDoEdital)
            .Where(d => !citados.Contains(d.Id))
            .OrderBy(d => d.ApresentacaoNoEdital == null)
            .ThenBy(d => d.ApresentacaoNoEdital!.Ordem)
            .ThenBy(d => d.CreatedAt)
            .ThenBy(d => d.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DocumentoAPublicar>> ListarDoProcessoAsync(
        Guid processoSeletivoId,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);

        return await _context.DocumentosAPublicar
            .AsNoTracking()
            .Where(d => d.ProcessoSeletivoId == processoSeletivoId && ids.Contains(d.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DocumentoAPublicar>> ListarAssinadosDosArquivosAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> arquivosGeradosIds, CancellationToken cancellationToken = default) =>
        await _context.DocumentosAPublicar.AsNoTracking()
            .Where(d => d.ProcessoSeletivoId == processoSeletivoId && d.Finalidade == FinalidadeDoDocumento.ListaAssinada
                && d.ArquivoGeradoId.HasValue && arquivosGeradosIds.Contains(d.ArquivoGeradoId.Value))
            .OrderByDescending(d => d.CreatedAt).ThenByDescending(d => d.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<string>> RemoverDoProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default)
    {
        List<DocumentoAPublicar> documentos = await _context.DocumentosAPublicar
            .Where(d => d.ProcessoSeletivoId == processoSeletivoId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        _context.DocumentosAPublicar.RemoveRange(documentos);
        return [.. documentos.Select(d => d.ChaveDefinitivaARemover).OfType<string>()];
    }

    public async Task AdicionarAsync(DocumentoAPublicar entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        await _context.DocumentosAPublicar.AddAsync(entity, cancellationToken).ConfigureAwait(false);
    }

    public void Atualizar(DocumentoAPublicar entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        _context.DocumentosAPublicar.Update(entity);
    }

    public async Task<IReadOnlyList<ArquivoPendenteVencido>> ListarPendentesVencidosAsync(
        DateTimeOffset agora, int limite, CancellationToken cancellationToken = default)
    {
        List<DocumentoAPublicar> lote = await _context.DocumentosAPublicar
            .AsNoTracking()
            .Where(PendenteVencido(agora))
            .OrderBy(d => d.ExpiraEm)
            .ThenBy(d => d.Id)
            .Take(limite)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. lote.Select(d => new ArquivoPendenteVencido(d.Id))];
    }

    public async Task<bool> RemoverSePendenteVencidoAsync(
        Guid id, DateTimeOffset agora, CancellationToken cancellationToken = default) =>
        await _context.DocumentosAPublicar.Where(d => d.Id == id).Where(PendenteVencido(agora))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) == 1;

    public void Remover(DocumentoAPublicar entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        _context.DocumentosAPublicar.Remove(entity);
    }

    private static Expression<Func<DocumentoAPublicar, bool>> PendenteVencido(DateTimeOffset agora) =>
        d => d.Situacao == StatusArquivoEnviado.Pendente && d.ExpiraEm <= agora;
}
