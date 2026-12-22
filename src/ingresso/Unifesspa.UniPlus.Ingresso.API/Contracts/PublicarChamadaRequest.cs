namespace Unifesspa.UniPlus.Ingresso.API.Contracts;

using Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>A chamada a publicar e quem ela convoca.</summary>
/// <param name="Numero">Número da chamada na fase, a partir de 1.</param>
/// <param name="InicioDoEnvio">Quando os convocados começam a enviar.</param>
/// <param name="FimDoEnvio">Quando o envio termina.</param>
/// <param name="Convocados">A lista inteira da chamada.</param>
public sealed record PublicarChamadaRequest(
    [property: ObrigatorioNoContrato] int Numero,
    [property: ObrigatorioNoContrato] DateTimeOffset? InicioDoEnvio,
    [property: ObrigatorioNoContrato] DateTimeOffset? FimDoEnvio,
    [property: ObrigatorioNoContrato] IReadOnlyList<ConvocadoRequest?>? Convocados)
{
    // O que falta vira valor que o domínio recusa junto com o resto. O início ausente vira o maior instante: o menor
    // passaria pela conferência do período.
    internal PublicarChamadaCommand ParaComando(Guid processoSeletivoId, Guid faseId) => new(
        processoSeletivoId,
        faseId,
        Numero,
        InicioDoEnvio ?? DateTimeOffset.MaxValue,
        FimDoEnvio ?? DateTimeOffset.MinValue,
        [.. (Convocados ?? []).Select(static item => new ConvocadoInformado(
            item?.NumeroInscricao, item?.OfertaCursoId ?? Guid.Empty, item?.ModalidadeCodigo, item?.Posicao ?? 0))]);
}
