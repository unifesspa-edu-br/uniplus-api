namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Parâmetros da consulta da banca que avalia a classificação.</summary>
public sealed class PedidoDosPareceres
{
    /// <summary>O cálculo que a banca avalia. Se já houver um mais recente, a consulta é recusada.</summary>
    [FromQuery(Name = "calculoId")]
    public Guid CalculoId { get; set; }

    [FromQuery(Name = "sentido"), AceitaCodigosDe<SentidoDoMotivo>]
    public string? Sentido { get; set; }

    [FromQuery(Name = "situacaoDoParecer"), AceitaCodigosDe<FiltroPelaSituacaoDoParecer>]
    public string? SituacaoDoParecer { get; set; }

    /// <summary>O valor de <c>grupoDeCausas</c> de uma inscrição ou de um grupo da situação dos pareceres.</summary>
    [FromQuery(Name = "grupoDeCausas")]
    public string? GrupoDeCausas { get; set; }

    [FromQuery(Name = "include_total")]
    public bool IncluirTotal { get; set; }
}
