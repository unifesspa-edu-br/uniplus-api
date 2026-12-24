namespace Unifesspa.UniPlus.Ingresso.Application.DTOs;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Contracts;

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
    /// <summary>As análises sem banca para as pessoas da chamada; ausente quando não foi possível apurar.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AvisosSobreAsBancasDto? AvisosSobreAsBancas { get; init; }

    internal static ChamadaPublicadaDto De(Chamada chamada, AnalisesSemBanca? semBanca) => new(
        chamada.Id,
        chamada.Numero,
        chamada.VersaoConfiguracaoId,
        chamada.DataPublicacao,
        chamada.PeriodoDeEnvio.Inicio,
        chamada.PeriodoDeEnvio.Fim,
        chamada.Convocacoes.Count)
    {
        AvisosSobreAsBancas = AvisosSobreAsBancasDto.De(semBanca),
    };
}
