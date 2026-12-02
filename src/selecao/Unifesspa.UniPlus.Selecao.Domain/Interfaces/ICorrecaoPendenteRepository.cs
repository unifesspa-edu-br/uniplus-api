namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public interface ICorrecaoPendenteRepository
{
    Task<CorrecaoPendente?> ObterPorPreenchimentoAsync(Guid preenchimentoId, CancellationToken cancellationToken = default);
    Task<CorrecoesDaInscricao> ObterDaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken = default);
    Task GravarAsync(CorrecoesDaInscricao correcoes, CancellationToken cancellationToken = default);
    Task RemoverAsync(CorrecaoPendente correcao, CancellationToken cancellationToken = default);
}
