namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Mvc;

/// <summary>Parâmetros da consulta da apuração.</summary>
public sealed class PedidoDaApuracao
{
    public string? Sugestao { get; set; }
    public string? NumeroDaInscricao { get; set; }
    [FromQuery(Name = "include_total")]
    public bool IncluirTotal { get; set; }
}
