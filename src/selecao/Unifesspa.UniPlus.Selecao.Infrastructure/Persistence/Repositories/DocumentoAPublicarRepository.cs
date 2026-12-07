namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;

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

    public async Task<DocumentoAPublicar?> ObterParaConfirmacaoAsync(Guid id, CancellationToken cancellationToken = default) =>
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
        CancellationToken cancellationToken = default)
    {
        return await _context.DocumentosAPublicar
            .AsNoTracking()
            .Where(d => d.ProcessoSeletivoId == processoSeletivoId)
            .Where(d => finalidade == null || d.Finalidade == finalidade)
            .OrderByDescending(d => d.CreatedAt)
            .ThenByDescending(d => d.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DocumentoAPublicar>> ListarAnexosNaoPublicadosAsync(
        Guid processoSeletivoId, CancellationToken cancellationToken = default)
    {
        return await _context.DocumentosAPublicar
            .Where(d => d.ProcessoSeletivoId == processoSeletivoId && d.Finalidade == FinalidadeDoDocumento.AnexoDoEdital)
            .Where(d => !_context.Set<AtoDoProcesso>().Any(a => a.DocumentoPrincipalId == d.Id || a.Anexos.Any(anexo => anexo.DocumentoAPublicarId == d.Id)))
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

    public async Task<IReadOnlyList<string>> RemoverDoProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default)
    {
        List<DocumentoAPublicar> documentos = await _context.DocumentosAPublicar
            .Where(d => d.ProcessoSeletivoId == processoSeletivoId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        _context.DocumentosAPublicar.RemoveRange(documentos);
        return [.. documentos.Where(d => d.ObjectKeyConfirmado is not null).Select(d => d.ObjectKeyConfirmado!)];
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

        return [.. lote.Select(d => new ArquivoPendenteVencido(d.Id, []))];
    }

    public async Task<bool> RemoverSePendenteVencidoAsync(
        Guid id, DateTimeOffset agora, Func<CancellationToken, Task> removerObjetos, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(removerObjetos);

        return await RemocaoDoPendenteVencido.ExecutarAsync(
            _context.Database,
            ct => _context.DocumentosAPublicar.Where(d => d.Id == id).Where(PendenteVencido(agora)).ExecuteDeleteAsync(ct),
            removerObjetos,
            cancellationToken).ConfigureAwait(false);
    }

    public void Remover(DocumentoAPublicar entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        // Sem soft-delete (EntityBase puro — DocumentoAPublicar não é ISoftDeletable).
        // Nenhum caso de uso remove um documento isolado pela entidade rastreada: o pendente vencido sai por
        // RemoverSePendenteVencidoAsync, condicionado no banco, e os do rascunho excluído por RemoverDoProcessoAsync.
        // Implementado por completude do contrato IRepository<T>.
        _context.DocumentosAPublicar.Remove(entity);
    }

    private static Expression<Func<DocumentoAPublicar, bool>> PendenteVencido(DateTimeOffset agora) =>
        d => d.Situacao == StatusArquivoEnviado.Pendente && d.ExpiraEm <= agora;
}
