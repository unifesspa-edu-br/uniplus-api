namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Lê um cálculo da classificação registrado só com a parte de algumas inscrições. Não autoriza: quem chama já decidiu a permissão antes
/// de qualquer leitura (ADR-0078).
/// </summary>
public interface ILeitorDoCalculoDasInscricoes
{
    /// <returns>
    /// O cálculo do processo, ou nulo quando ele não existe. Traz todas as ofertas de curso com as vagas e, das inscrições informadas,
    /// todas as participações, com as edições do ENEM, as eliminações, a vaga e as colocações na lista de espera. Das demais inscrições não
    /// traz nada.
    /// </returns>
    Task<CalculoDaClassificacao?> LerAsync(
        Guid processoId, Guid calculoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);
}
