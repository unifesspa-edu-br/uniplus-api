namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public interface ILeitorDasEdicoesDoEnem
{
    Task<IReadOnlyList<ResumoDaEdicaoDoEnem>> ResumirAsync(
        Guid processoSeletivoId, IReadOnlyCollection<string> edicoesCodigo, CancellationToken cancellationToken = default);
}
