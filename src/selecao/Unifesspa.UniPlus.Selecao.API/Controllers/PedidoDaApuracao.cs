namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

/// <summary>Parâmetros da consulta da apuração.</summary>
public sealed class PedidoDaApuracao
{
    [FromQuery(Name = "sugestao"), AceitaCodigosDe<SugestaoNaApuracao>]
    public string? Sugestao { get; set; }
    [FromQuery(Name = "situacaoDoParecer"), AceitaCodigosDe<SituacaoDoParecerNaApuracao>]
    public string? SituacaoDoParecer { get; set; }
    [FromQuery(Name = "numeroDaInscricao")]
    public string? NumeroDaInscricao { get; set; }
    [FromQuery(Name = "include_total")]
    public bool IncluirTotal { get; set; }
}
