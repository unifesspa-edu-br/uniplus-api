namespace Unifesspa.UniPlus.Configuracao.Domain.Interfaces;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;

/// <summary>
/// Repositório da entidade <see cref="TipoDocumento"/> (ADR-0054: banco isolado
/// <c>uniplus_configuracao</c>). Todas as leituras excluem registros
/// soft-deleted via query filter por convenção.
/// </summary>
public interface ITipoDocumentoRepository
{
    /// <summary>Carrega o tipo de documento rastreado pelo contexto, para mutação.</summary>
    Task<TipoDocumento?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Carrega o tipo de documento para leitura (<c>AsNoTracking</c>) — projeção em DTO.</summary>
    Task<TipoDocumento?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Lista tipos de documento vivos paginados por cursor keyset bidirecional
    /// (ADR-0026 + ADR-0089): ordena por <c>Id</c> (Guid v7, ADR-0032) e devolve
    /// os pontos de continuação de <c>prev</c>/<c>next</c> (nulas quando não há aquele lado).
    /// </summary>
    Task<(IReadOnlyList<TipoDocumento> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        TermoDeBusca? busca,
        string? categoria,
        string? afterSortKey,
        Guid? afterId,
        int limit,
        PaginationDirection direction,
        CancellationToken cancellationToken);

    Task AdicionarAsync(TipoDocumento tipo, CancellationToken cancellationToken);

    /// <summary>
    /// Dos ids pedidos, os tipos vivos pendentes de solicitação (criados ou com a proteção alterada e ainda fora
    /// de qualquer solicitação), rastreados para a solicitação os enviar.
    /// </summary>
    Task<IReadOnlyList<TipoDocumento>> ListarPendentesPorIdAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Os tipos vivos que ainda não têm a proteção aprovada, sem rastreamento, por código.</summary>
    Task<IReadOnlyList<TipoDocumento>> ListarSemProtecaoAprovadaAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Marca o tipo de documento para remoção; o <c>SoftDeleteInterceptor</c>
    /// converte em soft-delete preenchendo <c>DeletedBy</c>/<c>DeletedAt</c>.
    /// </summary>
    void Remover(TipoDocumento tipo);

    /// <summary>
    /// Verifica se existe tipo de documento vivo com o <paramref name="codigo"/>
    /// (comparação case-sensitive sobre o valor canônico do value object), excluindo
    /// opcionalmente um <paramref name="excluirId"/> (para a checagem na atualização).
    /// </summary>
    /// <remarks>
    /// Recebe o value object, não a string: quem chega aqui já passou pelo agregado,
    /// e um código que não é <see cref="CodigoTipoDocumento"/> não poderia existir na
    /// tabela. Tomar a string obrigaria a revalidar o que já foi validado e a inventar
    /// um desfecho para o valor inválido — desfecho que, sendo <c>false</c>, seria
    /// silencioso.
    /// </remarks>
    Task<bool> CodigoExisteEntreVivosAsync(
        CodigoTipoDocumento codigo,
        Guid? excluirId,
        CancellationToken cancellationToken);
}
