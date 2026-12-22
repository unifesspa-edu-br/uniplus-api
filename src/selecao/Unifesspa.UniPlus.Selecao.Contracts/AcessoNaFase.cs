namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A decisão sobre a fase e, quando não permite, o erro com que se recusa.</summary>
/// <param name="Resultado">A decisão.</param>
/// <param name="Recusa">Nulo quando o resultado permite.</param>
public sealed record AcessoNaFase(ResultadoDoAcesso Resultado, DomainError? Recusa);
