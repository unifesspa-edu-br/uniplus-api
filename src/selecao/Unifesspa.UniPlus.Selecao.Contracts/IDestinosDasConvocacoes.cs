namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>As bancas que avaliam cada convocação de uma chamada, pela versão do edital que a chamada fixou. Só lê.</summary>
public interface IDestinosDasConvocacoes
{
    /// <summary>
    /// Devolve o destino de cada convocação, na posição dela em <paramref name="convocacoes"/>: a mesma inscrição pode
    /// aparecer mais de uma vez. A versão ou a fase que não é do processo é o processo não encontrado.
    /// </summary>
    Task<Result<IReadOnlyList<DestinoDaConvocacao>>> CalcularAsync(
        Guid processoSeletivoId,
        ChaveLocal fase,
        Guid versaoConfiguracaoId,
        IReadOnlyList<ConvocacaoAEncaminhar> convocacoes,
        CancellationToken cancellationToken = default);
}
