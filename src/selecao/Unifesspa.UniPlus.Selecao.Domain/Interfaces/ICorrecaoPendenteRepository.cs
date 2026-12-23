namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public interface ICorrecaoPendenteRepository
{
    Task<CorrecoesDaInscricao> ObterDaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Só o que uma convocação recebe: os formulários que ela já enviou e o que se mudou neles depois do envio.
    /// </summary>
    Task<CorrecoesDaInscricao> ObterDaConvocacaoAsync(Guid inscricaoId, Guid convocacaoId, CancellationToken cancellationToken = default);
    Task GravarAsync(CorrecoesDaInscricao correcoes, CancellationToken cancellationToken = default);
    Task RemoverAsync(CorrecaoPendente correcao, CancellationToken cancellationToken = default);
}
