namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido para indicar a banca de pessoas convocadas, numa análise.</summary>
/// <param name="AnaliseId">A análise.</param>
/// <param name="BancaId">A banca, entre as da análise.</param>
/// <param name="ConvocacaoIds">As convocações das pessoas, de 1 a 100, sem repetir.</param>
public sealed record IndicarBancaRequest(
    [property: ObrigatorioNoContrato] Guid? AnaliseId,
    [property: ObrigatorioNoContrato] Guid? BancaId,
    [property: ObrigatorioNoContrato] IReadOnlyList<Guid>? ConvocacaoIds)
{
    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(IndicarBancaRequest);
}
