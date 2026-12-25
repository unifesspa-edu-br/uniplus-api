namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O ato de convocação como quem publica a chamada o informou; o que falta vem nulo e é recusado com o resto.</summary>
public sealed record AtoInformadoNaChamada(
    string? Numero,
    DateOnly? DataDoAto,
    string? Assinante,
    Guid? DocumentoPrincipalId,
    IReadOnlyList<AnexoDoAtoDaChamada> Anexos)
{
    /// <summary>O ato que não veio no pedido.</summary>
    public static AtoInformadoNaChamada Ausente { get; } = new(null, null, null, null, []);
}
