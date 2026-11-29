namespace Unifesspa.UniPlus.Configuracao.Domain.Interfaces;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Pagination;

/// <summary>
/// Repositório da entidade <see cref="TipoFase"/> (ADR-0054: banco isolado
/// <c>uniplus_configuracao</c>). Todas as leituras excluem registros soft-deleted
/// via query filter por convenção. Não há métodos de integridade referencial: a
/// tipo de fase não é referenciada por FK intra-banco (o consumo cross-módulo é
/// por snapshot-copy desacoplado, ADR-0061).
/// </summary>
public interface ITipoFaseRepository
{
    /// <summary>Carrega a fase rastreada pelo contexto, para mutação.</summary>
    Task<TipoFase?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Carrega a fase para leitura (<c>AsNoTracking</c>) — projeção em DTO.</summary>
    Task<TipoFase?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Lista fases vivas paginadas por cursor keyset bidirecional (ADR-0026 +
    /// ADR-0089): ordena por <c>Id</c> (Guid v7, ADR-0032) e devolve os pontos de continuação de
    /// <c>prev</c>/<c>next</c> (nulas quando não há aquele lado).
    /// </summary>
    Task<(IReadOnlyList<TipoFase> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        string? afterSortKey,
        Guid? afterId,
        int limit,
        PaginationDirection direction,
        CancellationToken cancellationToken);

    Task AdicionarAsync(TipoFase fase, CancellationToken cancellationToken);

    /// <summary>
    /// Marca a fase para remoção; o <c>SoftDeleteInterceptor</c> converte em
    /// soft-delete preenchendo <c>DeletedBy</c>/<c>DeletedAt</c>.
    /// </summary>
    void Remover(TipoFase fase);

    /// <summary>
    /// Verifica se existe fase viva com o <paramref name="codigo"/> (case-sensitive,
    /// sobre o valor normalizado por <c>Trim</c>), excluindo opcionalmente um
    /// <paramref name="excluirId"/> (para a checagem na atualização).
    /// </summary>
    Task<bool> CodigoExisteEntreVivosAsync(
        string codigo,
        Guid? excluirId,
        CancellationToken cancellationToken);
}
