namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposConceito;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>A escala do tipo de conceito numérico como chega no corpo da requisição.</summary>
public sealed record EscalaNumericaCommand(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    decimal? EscalaMinima,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    decimal? EscalaMaxima,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    int? CasasDecimais);
