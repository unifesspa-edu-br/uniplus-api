namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public interface ICorrecaoPendenteRepository
{
    Task<CorrecaoPendente?> ObterPorPreenchimentoAsync(Guid preenchimentoId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CorrecaoPendente>> ObterPorInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken = default);
    Task AdicionarAsync(CorrecaoPendente correcao, CancellationToken cancellationToken = default);
    Task AtualizarAsync(CorrecaoPendente correcao, CancellationToken cancellationToken = default);
    Task RemoverAsync(CorrecaoPendente correcao, CancellationToken cancellationToken = default);
}
