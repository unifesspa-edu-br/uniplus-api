namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.ComponentModel;
using System.Text.Json.Serialization;

/// <summary>A análise contestada no recurso, como o edital que rege o julgamento a chama.</summary>
public sealed record AnaliseContestadaDto(
    [property: Description("O nome da fase ou da etapa em que a decisão contestada foi tomada.")] string Nome,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: Description("A chamada em que a decisão foi publicada; ausente quando o resultado não é de chamada.")]
    ChamadaDaAnaliseContestadaDto? Chamada);

/// <summary>A chamada da decisão contestada.</summary>
public sealed record ChamadaDaAnaliseContestadaDto(
    Guid Id,
    [property: Description("O número da chamada no processo, a partir de 1.")] int Numero);
