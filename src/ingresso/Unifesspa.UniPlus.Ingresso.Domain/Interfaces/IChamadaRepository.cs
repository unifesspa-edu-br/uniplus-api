namespace Unifesspa.UniPlus.Ingresso.Domain.Interfaces;

using Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

public interface IChamadaRepository : IRepository<Chamada>
{
    Task<Chamada?> ObterComConvocacoesAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>A chamada da fase, para quem vai mudá-la; nula quando a fase não a tem.</summary>
    Task<Chamada?> ObterDaFaseAsync(
        Guid id, Guid processoSeletivoId, ChaveLocal faseChave, CancellationToken cancellationToken = default);

    Task AdicionarProrrogacaoAsync(ProrrogacaoDaChamada prorrogacao, CancellationToken cancellationToken = default);

    /// <summary>Se a fase do processo já usou o número, contando a chamada excluída, como o índice único conta.</summary>
    Task<bool> ExisteNumeroAsync(Guid processoSeletivoId, ChaveLocal faseChave, int numero, CancellationToken cancellationToken = default);
}
