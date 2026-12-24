namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Parâmetros da consulta das pessoas de um curso num cálculo da classificação.</summary>
public sealed class PedidoDasPessoasDoCalculo
{
    /// <summary>Só as pessoas nesta situação. Sem a permissão de consultar dados sensíveis, só ELIMINADA é aceita.</summary>
    [FromQuery(Name = "situacao"), AceitaCodigosDe<SituacaoNoCurso>]
    public string? Situacao { get; set; }

    /// <summary>
    /// O código de uma modalidade: só quem concorre nela, mesmo que ela não tenha vaga no curso. Exige a permissão de consultar dados
    /// sensíveis.
    /// </summary>
    [FromQuery(Name = "modalidade")]
    public string? Modalidade { get; set; }

    /// <summary>Só quem ocupou vaga de outra modalidade. Exige a permissão de consultar dados sensíveis.</summary>
    [FromQuery(Name = "remanejadas")]
    public bool Remanejadas { get; set; }

    [FromQuery(Name = "include_total")]
    public bool IncluirTotal { get; set; }
}
