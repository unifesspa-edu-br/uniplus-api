namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>O CPF completo das pessoas inscritas num processo, só para a consulta ao sistema acadêmico.</summary>
public interface ICpfsDasInscricoes
{
    /// <summary>A inscrição que não é do processo não aparece.</summary>
    Task<IReadOnlyDictionary<Guid, Cpf>> LerAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken);
}
