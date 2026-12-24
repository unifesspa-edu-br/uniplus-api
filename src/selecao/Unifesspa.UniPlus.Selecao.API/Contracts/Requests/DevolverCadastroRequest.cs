namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido para devolver um cadastro com parecer para nova análise.</summary>
/// <param name="Justificativa">O motivo da devolução, de 1 a 500 caracteres. É guardado cifrado e não volta na resposta.</param>
public sealed record DevolverCadastroRequest([property: ObrigatorioNoContrato] string? Justificativa)
{
    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(DevolverCadastroRequest);
}
