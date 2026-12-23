namespace Unifesspa.UniPlus.Ingresso.Application.DTOs;

using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;

/// <summary>Uma chamada publicada, sem as pessoas. O fim do envio é o que vale hoje, já com os adiamentos.</summary>
public sealed record ChamadaDto(
    Guid Id,
    int Numero,
    DateTimeOffset DataPublicacao,
    DateTimeOffset InicioDoEnvio,
    DateTimeOffset FimDoEnvio,
    int TotalDeConvocados)
{
    internal static ChamadaDto De(ResumoDaChamada chamada) => new(
        chamada.Id,
        chamada.Numero,
        chamada.DataPublicacao,
        chamada.InicioDoEnvio,
        chamada.FimDoEnvio,
        chamada.TotalDeConvocados);
}
