namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record EvidenciaDaCondicaoDto(
    CodigoComRotulo<FormaDaEvidenciaDoInep> Forma,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PartesRecebidas,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? TotalDePartes);
