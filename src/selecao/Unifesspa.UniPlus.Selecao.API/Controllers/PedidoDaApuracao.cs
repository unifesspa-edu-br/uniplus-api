namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Mvc;

/// <summary>Parâmetros da consulta da apuração.</summary>
public sealed class PedidoDaApuracao
{
    [FromQuery(Name = "sugestao")]
    public string? Sugestao { get; set; }
    [FromQuery(Name = "situacaoDoParecer")]
    public string? SituacaoDoParecer { get; set; }
    [FromQuery(Name = "numeroDaInscricao")]
    public string? NumeroDaInscricao { get; set; }
    [FromQuery(Name = "include_total")]
    public bool IncluirTotal { get; set; }
}
