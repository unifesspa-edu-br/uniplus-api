namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Devolução da proposta de um julgamento de recurso.</summary>
public sealed record DevolverPropostaDoJulgamentoRequest([property: ObrigatorioNoContrato] string? Justificativa)
{
    // A justificativa é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(DevolverPropostaDoJulgamentoRequest);
}
