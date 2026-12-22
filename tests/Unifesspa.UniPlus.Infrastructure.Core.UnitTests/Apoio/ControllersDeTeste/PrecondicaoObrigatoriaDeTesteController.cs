namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Apoio.ControllersDeTeste;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;

[ApiController]
[Route("precondicao")]
public sealed class PrecondicaoObrigatoriaDeTesteController : ControllerBase
{
    [HttpPut("padrao")]
    [PrecondicaoObrigatoria]
    public IActionResult Padrao() => NoContent();

    [HttpPut("formato-recusado")]
    [PrecondicaoObrigatoria(StatusDaVersaoFraca = StatusCodes.Status400BadRequest)]
    public IActionResult ComFormatoRecusado() => NoContent();
}
