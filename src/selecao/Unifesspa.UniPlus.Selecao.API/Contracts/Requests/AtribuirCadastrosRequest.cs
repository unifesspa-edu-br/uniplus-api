namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido para passar cadastros da banca a uma pessoa designada a ela.</summary>
/// <param name="AvaliacaoIds">Os cadastros, de 1 a 100, sem repetir.</param>
/// <param name="DesignacaoId">A designação de quem vai receber os cadastros.</param>
/// <param name="Justificativa">O motivo da atribuição, de 1 a 500 caracteres. É guardado cifrado e não volta na resposta.</param>
public sealed record AtribuirCadastrosRequest(
    [property: ObrigatorioNoContrato] IReadOnlyList<Guid>? AvaliacaoIds,
    [property: ObrigatorioNoContrato] Guid? DesignacaoId,
    [property: ObrigatorioNoContrato] string? Justificativa)
{
    // A justificativa é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(AtribuirCadastrosRequest);
}
