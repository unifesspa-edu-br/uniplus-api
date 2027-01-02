namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Mvc;

/// <summary>Os identificadores que endereçam uma pré-análise a partir do cadastro da banca de análise.</summary>
public sealed class RotaDaPreAnaliseDoConvocado : RotaDoCadastroDaBanca
{
    [FromRoute(Name = "preAnaliseId")]
    public Guid PreAnaliseId { get; set; }
}
