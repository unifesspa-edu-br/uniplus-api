namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

/// <summary>Consulta e registra as confirmações de interesse, no máximo uma por inscrição e chamada.</summary>
public interface IManifestacoesDeInteresseRepository
{
    /// <summary>A confirmação da inscrição na chamada, ou nulo quando ela ainda não confirmou.</summary>
    Task<ManifestacaoDeInteresseRecebida?> ObterAsync(Guid inscricaoId, NumeroDaChamada numeroDaChamada, CancellationToken cancellationToken = default);

    /// <summary>As confirmações da inscrição em todas as chamadas, no máximo uma em cada.</summary>
    Task<IReadOnlyList<ManifestacaoDeInteresseRecebida>> ListarDaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken = default);

    /// <summary>As confirmações das inscrições informadas no processo.</summary>
    Task<IReadOnlyList<ManifestacaoDeInteresseRecebida>> ListarDasInscricoesAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken = default);

    /// <summary>As confirmações da chamada, na ordem em que chegaram, paginadas por cursor bidirecional (ADR-0026, ADR-0089).</summary>
    Task<(IReadOnlyList<ManifestacaoDeInteresseRecebida> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarDaChamadaAsync(
        Guid processoSeletivoId, NumeroDaChamada numeroDaChamada, string? afterSortKey, Guid? afterId, int limit, PaginationDirection direction,
        CancellationToken cancellationToken = default);

    /// <summary>Adiciona a confirmação à transação atual.</summary>
    void Adicionar(ManifestacaoDeInteresseRecebida manifestacao);
}
