namespace Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Pagination;

/// <summary>
/// O registro da vigência do Termo de Confidencialidade e Responsabilidade, as versões publicadas. A linha do
/// registro é a trava da vigência na ordem única da ADR-0162: exclusiva na publicação, compartilhada na criação de pedido
/// protegido.
/// </summary>
public interface ITermoDeConfidencialidadeRepository
{
    /// <summary>
    /// Trava o registro com <c>FOR SHARE</c> até o fim da transação e devolve a versão vigente, nula se nenhuma foi
    /// publicada. A publicação concorrente espera esta transação; a que já travou o registro é esperada e relida.
    /// </summary>
    Task<VersaoDoTermoDeConfidencialidade?> ObterVigenteSobTravaCompartilhadaAsync(CancellationToken cancellationToken = default);

    /// <summary>Trava o registro com <c>FOR UPDATE</c> até o fim da transação e o devolve rastreado, com a vigente.</summary>
    Task<(TermoDeConfidencialidade Termo, VersaoDoTermoDeConfidencialidade? Vigente)> ObterParaPublicarAsync(CancellationToken cancellationToken = default);

    /// <summary>A versão vigente, sem trava, para a consulta.</summary>
    Task<VersaoDoTermoDeConfidencialidade?> ObterVigenteAsync(CancellationToken cancellationToken = default);

    Task<VersaoDoTermoDeConfidencialidade?> ObterVersaoAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// As versões em ordem crescente de número, da primeira à mais recente, paginadas por cursor cuja chave de ordenação é
    /// o número da versão (o <c>Id</c> só desempata).
    /// </summary>
    Task<(IReadOnlyList<VersaoDoTermoDeConfidencialidade> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarVersoesAsync(
        string? afterSortKey, Guid? afterId, int limit, PaginationDirection direction, CancellationToken cancellationToken = default);

    Task AdicionarAceiteAsync(AceiteDoTermoDeConfidencialidade aceite, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AceiteDoTermoDeConfidencialidade>> ListarAceitesDaConcessaoAsync(Guid concessaoId, CancellationToken cancellationToken = default);

    Task AdicionarVersaoAsync(VersaoDoTermoDeConfidencialidade versao, CancellationToken cancellationToken = default);
}
