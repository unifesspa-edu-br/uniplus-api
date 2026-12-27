namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Lê um cálculo da classificação registrado com tudo o que ele concluiu sobre todas as inscrições, que podem ser dezenas de milhares.
/// Quem precisa de só algumas usa <see cref="ILeitorDoCalculoDasInscricoes"/>. Não autoriza: quem chama já decidiu a permissão antes de
/// qualquer leitura (ADR-0078).
/// </summary>
public interface ILeitorDoCalculoInteiro
{
    /// <returns>
    /// O cálculo do processo, ou nulo quando ele não existe. Traz as inscrições e as ofertas de curso, com as vagas e as participações, e
    /// cada participação com a vaga ocupada, as colocações na lista de espera, as edições do ENEM e as eliminações.
    /// </returns>
    Task<CalculoDaClassificacao?> LerAsync(Guid processoId, Guid calculoId, CancellationToken cancellationToken = default);
}
