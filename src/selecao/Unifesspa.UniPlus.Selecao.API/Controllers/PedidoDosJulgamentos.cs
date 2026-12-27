namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Filtro da lista de julgamentos de recurso da banca.</summary>
public sealed class PedidoDosJulgamentos
{
    [FromQuery(Name = "situacao"), AceitaCodigosDe<SituacaoDoJulgamento>]
    public string? Situacao { get; set; }

    [FromQuery(Name = "include_total")]
    public bool IncluirTotal { get; set; }
}
