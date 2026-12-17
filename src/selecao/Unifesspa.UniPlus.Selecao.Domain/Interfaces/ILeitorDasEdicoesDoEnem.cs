namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public interface ILeitorDasEdicoesDoEnem
{
    Task<IReadOnlyList<ResumoDaEdicaoDoEnem>> ResumirAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, IReadOnlyCollection<string> edicoesCodigo, CancellationToken cancellationToken = default);
}
