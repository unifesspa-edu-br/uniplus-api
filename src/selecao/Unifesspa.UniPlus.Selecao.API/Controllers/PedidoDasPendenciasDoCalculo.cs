namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Parâmetros da consulta de pendências do cálculo da classificação.</summary>
public sealed class PedidoDasPendenciasDoCalculo
{
    /// <summary>A causa da pendência, obrigatória: cada consulta traz as inscrições de uma causa.</summary>
    [FromQuery(Name = "causa"), AceitaCodigosDe<CausaDaPendenciaDoCalculo>]
    public string? Causa { get; set; }

    [FromQuery(Name = "include_total")]
    public bool IncluirTotal { get; set; }
}
