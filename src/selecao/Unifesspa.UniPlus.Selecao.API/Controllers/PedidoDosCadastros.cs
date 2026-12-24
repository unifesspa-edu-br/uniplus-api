namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Filtros da lista de cadastros da banca.</summary>
public sealed class PedidoDosCadastros
{
    [FromQuery(Name = "situacao"), AceitaCodigosDe<SituacaoDoCadastroNaBanca>]
    public string? Situacao { get; set; }

    [FromQuery(Name = "modalidade")]
    public string? Modalidade { get; set; }

    [FromQuery(Name = "chamadaId")]
    public Guid? ChamadaId { get; set; }

    /// <summary>Só os cadastros que estão com quem consulta.</summary>
    [FromQuery(Name = "atribuidaAMim")]
    public bool AtribuidaAMim { get; set; }

    [FromQuery(Name = "include_total")]
    public bool IncluirTotal { get; set; }
}
