namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O número de cada inscrição de um processo, para outro módulo mostrar quem ele só conhece pelo identificador.</summary>
public interface INumerosDasInscricoes
{
    /// <summary>A inscrição que não é do processo, ou que ainda não recebeu número, não aparece.</summary>
    Task<IReadOnlyDictionary<Guid, string>> LerAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);
}
