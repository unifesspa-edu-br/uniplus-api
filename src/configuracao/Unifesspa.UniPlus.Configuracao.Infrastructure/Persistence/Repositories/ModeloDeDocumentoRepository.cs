namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Pagination;

public sealed class ModeloDeDocumentoRepository(UniPlusDbContext context) : IModeloDeDocumentoRepository
{
    private static readonly Expression<Func<ArquivoDoModeloDeDocumento, bool>> ArquivoConfirmado =
        a => a.Situacao == SituacaoDoArquivoDoModelo.Confirmado;

    private static readonly Expression<Func<ModeloDeDocumento, IEnumerable<ArquivoDoModeloDeDocumento>>> ArquivosConfirmadosECopiados = CriarFiltroDeArquivosCopiados();

    private readonly UniPlusDbContext _context = context ?? throw new ArgumentNullException(nameof(context));
    private DbSet<ArquivoDoModeloDeDocumento> Arquivos => _context.Set<ArquivoDoModeloDeDocumento>();

    public async Task<IReadOnlyDictionary<Guid, TipoDocumento>> ObterTiposAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await _context.TiposDocumento.IgnoreQueryFilters().AsNoTracking().Where(t => ids.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, cancellationToken).ConfigureAwait(false);

    public Task<ModeloDeDocumento?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken) =>
        _context.ModelosDeDocumentoDoCadastro.AsNoTracking().Include(m => m.Arquivos).FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<ModeloDeDocumento?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken) =>
        _context.ModelosDeDocumentoDoCadastro.Include(m => m.Arquivos).FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<ModeloDeDocumento?> ObterPorArquivoIdAsync(Guid arquivoId, CancellationToken cancellationToken) =>
        _context.ModelosDeDocumentoDoCadastro.Include(m => m.Arquivos).FirstOrDefaultAsync(m => m.Arquivos.Any(a => a.Id == arquivoId), cancellationToken);

    public Task<ModeloDeDocumento?> ObterAtivoDoTipoAsync(Guid tipoId, CancellationToken cancellationToken) =>
        _context.ModelosDeDocumentoDoCadastro.Include(m => m.Arquivos).FirstOrDefaultAsync(m => m.TipoDeDocumentoId == tipoId && m.Situacao == SituacaoDoModeloDeDocumento.Ativo, cancellationToken);

    public Task<bool> ExisteCopiaPendenteAsync(CancellationToken cancellationToken)
    {
        IQueryable<ArquivoDoModeloDeDocumento> confirmados = Arquivos.Where(ArquivoConfirmado);
        return _context.ModelosDeDocumentoDoCadastro.AsNoTracking()
            .Where(m => m.Situacao == SituacaoDoModeloDeDocumento.Ativo)
            .AnyAsync(m => confirmados.Any(a => a.ModeloDeDocumentoId == m.Id && a.CopiadoAoAcervoEm == null), cancellationToken);
    }

    public async Task<IReadOnlyList<ModeloDeDocumento>> ListarAtivosComArquivoCopiadoAsync(CancellationToken cancellationToken) =>
        await AtivosComArquivoCopiado().ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<ModeloDeDocumento?> ObterAtivoDoTipoComArquivoCopiadoAsync(Guid tipoId, CancellationToken cancellationToken) =>
        AtivosComArquivoCopiado().FirstOrDefaultAsync(m => m.TipoDeDocumentoId == tipoId, cancellationToken);

    public async Task MarcarCopiadoAoAcervoAsync(Guid arquivoId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        await Arquivos.Where(a => a.Id == arquivoId && a.CopiadoAoAcervoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.CopiadoAoAcervoEm, instante), cancellationToken).ConfigureAwait(false);

    private IQueryable<ModeloDeDocumento> AtivosComArquivoCopiado()
    {
        IQueryable<ArquivoDoModeloDeDocumento> confirmados = Arquivos.Where(ArquivoConfirmado);
        return _context.ModelosDeDocumentoDoCadastro.AsNoTracking()
            .Where(m => m.Situacao == SituacaoDoModeloDeDocumento.Ativo &&
                confirmados.Any(a => a.ModeloDeDocumentoId == m.Id && a.CopiadoAoAcervoEm != null))
            .Include(ArquivosConfirmadosECopiados);
    }

    private static Expression<Func<ModeloDeDocumento, IEnumerable<ArquivoDoModeloDeDocumento>>> CriarFiltroDeArquivosCopiados()
    {
        ParameterExpression arquivo = ArquivoConfirmado.Parameters[0];
        BinaryExpression copiado = Expression.NotEqual(Expression.Property(arquivo, nameof(ArquivoDoModeloDeDocumento.CopiadoAoAcervoEm)),
            Expression.Constant(null, typeof(DateTimeOffset?)));
        Expression<Func<ArquivoDoModeloDeDocumento, bool>> filtro = Expression.Lambda<Func<ArquivoDoModeloDeDocumento, bool>>(
            Expression.AndAlso(ArquivoConfirmado.Body, copiado), arquivo);
        ParameterExpression modelo = Expression.Parameter(typeof(ModeloDeDocumento), "modelo");
        MethodCallExpression arquivos = Expression.Call(typeof(Enumerable), nameof(Enumerable.Where), [typeof(ArquivoDoModeloDeDocumento)],
            Expression.Property(modelo, nameof(ModeloDeDocumento.Arquivos)), filtro);
        return Expression.Lambda<Func<ModeloDeDocumento, IEnumerable<ArquivoDoModeloDeDocumento>>>(arquivos, modelo);
    }

    public Task<bool> TipoDeDocumentoExisteAsync(Guid tipoId, CancellationToken cancellationToken) =>
        _context.TiposDocumento.AnyAsync(t => t.Id == tipoId, cancellationToken);

    public async Task AdicionarArquivoAsync(ArquivoDoModeloDeDocumento arquivo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        await Arquivos.AddAsync(arquivo, cancellationToken).ConfigureAwait(false);
    }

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
