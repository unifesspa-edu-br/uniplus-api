namespace Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;

using System.Text.Json.Serialization;

using Domain.Enums;

public sealed record EdicaoDoEnemDto(
    string Edicao, int TotalDeInscricoes, DateTimeOffset? EncerramentoDasInscricoes,
    SituacaoDaConsultaAoInepDto Situacao, UltimoEnvioDaEdicaoDto? UltimoEnvio,
    int PartesRecebidas, int TotalDeOcorrencias, int ConflitosPendentes);

public sealed record UltimoEnvioDaEdicaoDto(
    Guid Id, DateTimeOffset GeradoEm, int TotalDeCpfs, int TotalDePartes, bool GeradoDepoisDoEncerramento);

[JsonConverter(typeof(JsonStringEnumConverter<SituacaoDaConsultaAoInepDto>))]
public enum SituacaoDaConsultaAoInepDto
{
    [JsonStringEnumMemberName("NAO_EXIGIDA")]
    NaoExigida = SituacaoDaConsultaAoInep.NaoExigida,
    [JsonStringEnumMemberName("POR_FAZER")]
    PorFazer = SituacaoDaConsultaAoInep.PorFazer,
    [JsonStringEnumMemberName("RETORNO_AGUARDADO")]
    RetornoAguardado = SituacaoDaConsultaAoInep.RetornoAguardado,
    [JsonStringEnumMemberName("CONCLUIDA")]
    Concluida = SituacaoDaConsultaAoInep.Concluida,
}
