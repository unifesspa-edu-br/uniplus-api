namespace Unifesspa.UniPlus.Ingresso.API.Contracts;

using Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>O novo fim do envio e o motivo do adiamento.</summary>
/// <param name="FimDoEnvio">Quando o envio passa a terminar; posterior ao fim atual.</param>
/// <param name="Motivo">Por que o envio está sendo adiado, em até 500 caracteres.</param>
public sealed record ProrrogarChamadaRequest(
    [property: ObrigatorioNoContrato] DateTimeOffset? FimDoEnvio,
    [property: ObrigatorioNoContrato, TamanhoMaximoNoContrato(MotivoInformado.MaximoDeCaracteres)] string? Motivo)
{
    // O que falta vira valor que o domínio recusa junto com o resto.
    internal ProrrogarChamadaCommand ParaComando(Guid processoSeletivoId, Guid faseId, Guid chamadaId) =>
        new(processoSeletivoId, faseId, chamadaId, FimDoEnvio ?? DateTimeOffset.MinValue, Motivo);
}
