namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Decisão de um julgamento de recurso. O sentido não se informa: é o apurado na votação.</summary>
public sealed record DecidirJulgamentoDeRecursoRequest(
    [property: ObrigatorioNoContrato] Guid? PropostaId,
    [property: ObrigatorioNoContrato] Guid? MotivoId,
    [property: ObrigatorioNoContrato] string? Justificativa)
{
    // O motivo tem sentido e a justificativa é dado protegido: nenhum dos dois pode chegar aos logs.
    public override string ToString() => nameof(DecidirJulgamentoDeRecursoRequest);
}
