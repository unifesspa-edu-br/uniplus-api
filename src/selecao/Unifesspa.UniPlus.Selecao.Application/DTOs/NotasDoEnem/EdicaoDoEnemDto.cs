namespace Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;

using System.Text.Json.Serialization;

using Domain.Enums;
using Domain.Services;
using Domain.ValueObjects;

public sealed record EdicaoDoEnemDto(
    string Edicao, int TotalDeInscricoes, DateTimeOffset? EncerramentoDasInscricoes,
    SituacaoDaConsultaAoInepDto Situacao, UltimoEnvioDaEdicaoDto? UltimoEnvio,
    int PartesRecebidas, int TotalDeOcorrencias)
{
    public static EdicaoDoEnemDto De(ResumoDaEdicaoDoEnem resumo, DateTimeOffset? encerramento)
    {
        ArgumentNullException.ThrowIfNull(resumo);
        ResumoDoUltimoEnvio? envio = resumo.UltimoEnvio;
        SituacaoDaConsultaAoInep situacao = SituacaoDaConsultaAoInepRegra.Calcular(
            resumo.TotalDeInscricoes, encerramento, envio?.GeradoEm, envio?.TotalDePartes ?? 0, resumo.PartesRecebidas);
        UltimoEnvioDaEdicaoDto? ultimo = envio is null ? null : new(envio.Id, envio.GeradoEm,
            envio.TotalDeCpfs, envio.TotalDePartes, encerramento is not null && envio.GeradoEm > encerramento);
        return new(resumo.EdicaoCodigo, resumo.TotalDeInscricoes, encerramento,
            (SituacaoDaConsultaAoInepDto)situacao, ultimo, resumo.PartesRecebidas, resumo.TotalDeOcorrencias);
    }
}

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
