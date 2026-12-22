namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>As inscrições enviadas de um processo, pelo número, para quem publica a lista de uma chamada.</summary>
public interface IInscricoesAConvocar
{
    /// <summary>Devolve só as enviadas do processo; o número sem inscrição enviada não aparece.</summary>
    Task<IReadOnlyDictionary<string, InscricaoAConvocar>> PorNumerosAsync(
        Guid processoSeletivoId, IReadOnlyCollection<string> numeros, CancellationToken cancellationToken = default);
}
