namespace Unifesspa.UniPlus.Ingresso.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Recusas sobre a chamada que mais de uma operação devolve.</summary>
public static class ChamadaErrors
{
    public static DomainError NaoEncontrada() => new(ChamadaErrorCodes.NaoEncontrada, "Confira a chamada desta fase.");
}
