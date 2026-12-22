namespace Unifesspa.UniPlus.Ingresso.Application.DTOs;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;

/// <summary>O que a publicação devolve: a chamada gravada e quantas pessoas ela convoca.</summary>
public sealed record ChamadaPublicadaDto(
    Guid Id,
    int Numero,
    Guid VersaoConfiguracaoId,
    DateTimeOffset DataPublicacao,
    DateTimeOffset InicioDoEnvio,
    DateTimeOffset FimDoEnvio,
    int TotalDeConvocados)
{
    internal static ChamadaPublicadaDto De(Chamada chamada) => new(
        chamada.Id,
        chamada.Numero,
        chamada.VersaoConfiguracaoId,
        chamada.DataPublicacao,
        chamada.PeriodoDeEnvio.Inicio,
        chamada.PeriodoDeEnvio.Fim,
        chamada.Convocacoes.Count);
}
