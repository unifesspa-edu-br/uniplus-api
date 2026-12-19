namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido de escolha da linha do conflito para um curso.</summary>
public sealed record DecidirConflitoDoRetornoDoInepRequest(
    [property: ObrigatorioNoContrato] int NumeroDaLinha,
    string? Justificativa)
{
    // A justificativa é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(DecidirConflitoDoRetornoDoInepRequest);
}
