namespace Unifesspa.UniPlus.Ingresso.API.Contracts;

using Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>A chamada a publicar, com a confirmação da proposta que foi consultada e o ato de convocação que sai com ela.</summary>
/// <param name="Numero">Número da chamada na fase, a partir de 1.</param>
/// <param name="InicioDoEnvio">Quando os convocados começam a enviar.</param>
/// <param name="FimDoEnvio">Quando o envio termina.</param>
/// <param name="ResumoDaProposta">O resumo que a consulta da proposta devolveu.</param>
/// <param name="Ato">O ato de convocação que publica a chamada.</param>
public sealed record PublicarChamadaRequest(
    [property: ObrigatorioNoContrato] int Numero,
    [property: ObrigatorioNoContrato] DateTimeOffset? InicioDoEnvio,
    [property: ObrigatorioNoContrato] DateTimeOffset? FimDoEnvio,
    [property: ObrigatorioNoContrato] string? ResumoDaProposta,
    [property: ObrigatorioNoContrato] AtoDaChamadaRequest? Ato)
{
    // O que falta vira valor que o domínio recusa junto com o resto. O início ausente vira o maior instante: o menor
    // passaria pela conferência do período.
    internal PublicarChamadaCommand ParaComando(Guid processoSeletivoId, Guid faseId) => new(
        processoSeletivoId,
        faseId,
        Numero,
        InicioDoEnvio ?? DateTimeOffset.MaxValue,
        FimDoEnvio ?? DateTimeOffset.MinValue,
        ResumoDaProposta,
        Ato?.ParaComando() ?? AtoInformadoNaChamada.Ausente);
}
