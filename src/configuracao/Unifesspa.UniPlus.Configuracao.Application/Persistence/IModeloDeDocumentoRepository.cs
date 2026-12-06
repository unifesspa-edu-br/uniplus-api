namespace Unifesspa.UniPlus.Configuracao.Application.Persistence;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Pagination;

public sealed record FiltroDosModelosDeDocumento(Guid? TipoDeDocumentoId, SituacaoDoModeloDeDocumento? Situacao);

public interface IModeloDeDocumentoRepository : IArquivoEnviadoRepository
{
    Task<IReadOnlyDictionary<Guid, TipoDocumento>> ObterTiposAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
    Task<ModeloDeDocumento?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken);
    Task<ModeloDeDocumento?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ModeloDeDocumento?> ObterPorArquivoIdAsync(Guid arquivoId, CancellationToken cancellationToken);
    Task<ModeloDeDocumento?> ObterAtivoDoTipoAsync(Guid tipoId, CancellationToken cancellationToken);
    Task<bool> ExisteCopiaPendenteAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ModeloDeDocumento>> ListarAtivosComArquivoCopiadoAsync(CancellationToken cancellationToken);
    Task<ModeloDeDocumento?> ObterAtivoDoTipoComArquivoCopiadoAsync(Guid tipoId, CancellationToken cancellationToken);
    Task MarcarCopiadoAoAcervoAsync(Guid arquivoId, DateTimeOffset instante, CancellationToken cancellationToken);
    Task<bool> TipoDeDocumentoExisteAsync(Guid tipoId, CancellationToken cancellationToken);
    Task AdicionarAsync(ModeloDeDocumento modelo, CancellationToken cancellationToken);
    Task AdicionarArquivoAsync(ArquivoDoModeloDeDocumento arquivo, CancellationToken cancellationToken);
    Task<(IReadOnlyList<ModeloDeDocumento> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        FiltroDosModelosDeDocumento filtro, string? afterSortKey, Guid? afterId, int limit, PaginationDirection direction, CancellationToken cancellationToken);
}
