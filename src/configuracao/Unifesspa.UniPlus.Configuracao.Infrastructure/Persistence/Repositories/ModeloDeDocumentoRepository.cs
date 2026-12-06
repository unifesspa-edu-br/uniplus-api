namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Npgsql;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Pagination;

public sealed class ModeloDeDocumentoRepository(UniPlusDbContext context) : IModeloDeDocumentoRepository
{
    private readonly UniPlusDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
    private DbSet<ArquivoDoModeloDeDocumento> Arquivos => _context.Set<ArquivoDoModeloDeDocumento>();

    public Task<ModeloDeDocumento?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken) =>
        _context.ModelosDeDocumentoDoCadastro.Include(m => m.Arquivos).FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<ModeloDeDocumento?> ObterPorArquivoIdAsync(Guid arquivoId, CancellationToken cancellationToken) =>
        _context.ModelosDeDocumentoDoCadastro.Include(m => m.Arquivos).FirstOrDefaultAsync(m => m.Arquivos.Any(a => a.Id == arquivoId), cancellationToken);

    public Task<ModeloDeDocumento?> ObterAtivoDoTipoAsync(Guid tipoId, CancellationToken cancellationToken) =>
        _context.ModelosDeDocumentoDoCadastro.Include(m => m.Arquivos).FirstOrDefaultAsync(m => m.TipoDeDocumentoId == tipoId && m.Situacao == SituacaoDoModeloDeDocumento.Ativo, cancellationToken);

    public Task<bool> TipoDeDocumentoExisteAsync(Guid tipoId, CancellationToken cancellationToken) =>
        _context.TiposDocumento.AnyAsync(t => t.Id == tipoId, cancellationToken);

    public Task<bool> ExisteModeloDoTipoAsync(Guid tipoId, CancellationToken cancellationToken) =>
        _context.ModelosDeDocumentoDoCadastro.AnyAsync(m => m.TipoDeDocumentoId == tipoId, cancellationToken);

    public async Task AdicionarAsync(ModeloDeDocumento modelo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        await _context.ModelosDeDocumentoDoCadastro.AddAsync(modelo, cancellationToken).ConfigureAwait(false);
    }

    public async Task<(IReadOnlyList<ModeloDeDocumento> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        FiltroDosModelosDeDocumento filtro, string? afterSortKey, Guid? afterId, int limit, PaginationDirection direction, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        IQueryable<ModeloDeDocumento> query = _context.ModelosDeDocumentoDoCadastro.AsNoTracking().Include(m => m.Arquivos);
        if (filtro.TipoDeDocumentoId is { } tipo) query = query.Where(m => m.TipoDeDocumentoId == tipo);
        if (filtro.Situacao is { } situacao) query = query.Where(m => m.Situacao == situacao);
        IQueryable<ModeloOrdenado> linhas = query.Select(m => new ModeloOrdenado { Id = m.Id, Nome = m.Nome, Entidade = m });
        CondicoesDoFiltro condicoes = CondicoesDoFiltro.De(ParteDoFiltro.De(filtro.TipoDeDocumentoId), ParteDoFiltro.De(filtro.Situacao?.ToString()));
        KeysetSort<ModeloOrdenado> ordem = new([KeysetSortColumn<ModeloOrdenado>.For("nome", m => m.Nome, m => m.Nome, SortDirection.Ascending)],
            (partes, id) => new ModeloOrdenado { Id = id, Nome = partes[0] }, condicoes);
        OrderedKeysetPage<ModeloOrdenado> page = await OrderedKeysetCursor.ApplyAsync(linhas, ordem, afterSortKey, afterId, limit, direction, cancellationToken).ConfigureAwait(false);
        return ([.. page.Items.Select(m => m.Entidade)], page.Previous, page.Next);
    }

    public async Task<bool> TentarReivindicarConfirmacaoAsync(Guid id, CancellationToken cancellationToken = default)
    {
        IDbContextTransaction? transacao = _context.Database.CurrentTransaction;
        if (transacao is not null) await transacao.CreateSavepointAsync("confirmacao_modelo", cancellationToken).ConfigureAwait(false);
        bool reivindicado = await TentarAtualizarAsync(id, transacao, cancellationToken).ConfigureAwait(false);
        if (transacao is not null) await transacao.ReleaseSavepointAsync("confirmacao_modelo", cancellationToken).ConfigureAwait(false);
        return reivindicado;
    }

    private async Task<bool> TentarAtualizarAsync(Guid id, IDbContextTransaction? transacao, CancellationToken cancellationToken)
    {
        try
        {
            return await ReivindicarAsync(id, cancellationToken).ConfigureAwait(false) == 1;
        }
        catch (PostgresException e) when (e.SqlState == "23505" && e.ConstraintName == RestricoesDoBanco.ArquivoDoModeloFormatoConfirmado)
        {
            if (transacao is not null) await transacao.RollbackToSavepointAsync("confirmacao_modelo", cancellationToken).ConfigureAwait(false);
            return false;
        }
    }

    private Task<int> ReivindicarAsync(Guid id, CancellationToken cancellationToken) =>
        Arquivos.Where(a => a.Id == id && a.Situacao == SituacaoDoArquivoDoModelo.Pendente)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Situacao, SituacaoDoArquivoDoModelo.Confirmado), cancellationToken);

    public async Task<IReadOnlyList<ArquivoPendenteVencido>> ListarPendentesVencidosAsync(DateTimeOffset agora, int limite, CancellationToken cancellationToken = default)
    {
        List<ArquivoDoModeloDeDocumento> lote = await Arquivos.AsNoTracking().Where(PendenteVencido(agora))
            .OrderBy(a => a.ExpiraEm).ThenBy(a => a.Id).Take(limite).ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. lote.Select(a => new ArquivoPendenteVencido(a.Id, [a.ObjectKey, a.ChaveDaCopiaGravada]))];
    }

    public Task<bool> RemoverSePendenteVencidoAsync(Guid id, DateTimeOffset agora, Func<CancellationToken, Task> removerObjetos, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(removerObjetos);
        return RemocaoDoPendenteVencido.ExecutarAsync(_context.Database,
            ct => Arquivos.Where(a => a.Id == id).Where(PendenteVencido(agora)).ExecuteDeleteAsync(ct), removerObjetos, cancellationToken);
    }

    private static Expression<Func<ArquivoDoModeloDeDocumento, bool>> PendenteVencido(DateTimeOffset agora) =>
        a => a.Situacao == SituacaoDoArquivoDoModelo.Pendente && a.ExpiraEm <= agora;

    private sealed class ModeloOrdenado : IIdentificavel
    {
        public Guid Id { get; init; }
        public string Nome { get; init; } = string.Empty;
        public ModeloDeDocumento Entidade { get; init; } = null!;
    }
}
