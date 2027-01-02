namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido para devolver uma pré-análise concluída a quem a fez.</summary>
/// <param name="Justificativa">
/// O motivo da devolução, de 1 a 500 caracteres. É guardado cifrado, e só quem vai refazer a pré-análise o lê.
/// </param>
public sealed record DevolverPreAnaliseRequest([property: ObrigatorioNoContrato] string? Justificativa)
{
    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(DevolverPreAnaliseRequest);
}
