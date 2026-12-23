namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê, de uma vez, as inscrições enviadas do processo que participam da classificação, sem CPF, sem nome e sem resposta. A
/// inscrição em rascunho e a cancelada não participam. Não autoriza: quem chama já decidiu a permissão antes de qualquer
/// leitura (ADR-0078).
/// </summary>
public interface ILeitorDasInscricoesParticipantes
{
    /// <returns>As inscrições enviadas, na ordem dos identificadores.</returns>
    Task<IReadOnlyList<InscricaoParticipante>> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <returns>Quantas são as inscrições enviadas, sem lê-las.</returns>
    Task<int> ContarAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);
}

/// <summary>Uma inscrição enviada, com o que ela fixou e escolheu.</summary>
/// <param name="Opcoes">As opções de curso como foram gravadas, sem conferência contra a versão vigente.</param>
/// <param name="PrimeiroEnvioEm">O instante do primeiro envio, o menor entre os comprovantes; nulo quando não há comprovante.</param>
public sealed record InscricaoParticipante(
    Guid Id, string? NumeroInscricao, Guid VersaoFormularioId, OpcoesDeCursoDaInscricao Opcoes, DateTimeOffset? PrimeiroEnvioEm);
