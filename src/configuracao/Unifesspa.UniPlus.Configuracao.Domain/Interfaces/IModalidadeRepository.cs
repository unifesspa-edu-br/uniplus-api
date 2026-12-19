namespace Unifesspa.UniPlus.Configuracao.Domain.Interfaces;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Pagination;

/// <summary>
/// Repositório da entidade <see cref="Modalidade"/> (ADR-0054: banco isolado
/// <c>uniplus_configuracao</c>). As leituras excluem registros removidos.
/// </summary>
public interface IModalidadeRepository
{
    /// <summary>Carrega a modalidade rastreada pelo contexto, para mutação.</summary>
    Task<Modalidade?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Carrega a modalidade para leitura (<c>AsNoTracking</c>) — projeção em DTO.</summary>
    Task<Modalidade?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Lista modalidades ativas paginadas por cursor keyset bidirecional (ADR-0026 +
    /// ADR-0089): ordena por <c>Id</c> (Guid v7, ADR-0032) e devolve os pontos de continuação de
    /// <c>prev</c>/<c>next</c> (nulas quando não há aquele lado).
    /// </summary>
    Task<(IReadOnlyList<Modalidade> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        string? afterSortKey,
        Guid? afterId,
        int limit,
        PaginationDirection direction,
        CancellationToken cancellationToken);

    /// <summary>As modalidades ativas, sem rastreamento: o que a alteração da definição de um dado pode deixar sem valer.</summary>
    Task<IReadOnlyList<Modalidade>> ListarVivasAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Verifica se existe modalidade ativa com o <paramref name="nome"/> (comparação exata, sobre o valor
    /// aparado), excluindo opcionalmente um <paramref name="excluirId"/> (para a checagem na atualização).
    /// </summary>
    Task<bool> NomeExisteEntreVivosAsync(
        string nome,
        Guid? excluirId,
        CancellationToken cancellationToken);
}
