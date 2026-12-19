namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

public sealed record EvidenciaDaCondicaoDto(
    CodigoComRotulo<FormaDaEvidenciaDaApuracao> Forma,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PartesRecebidas,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? TotalDePartes);
