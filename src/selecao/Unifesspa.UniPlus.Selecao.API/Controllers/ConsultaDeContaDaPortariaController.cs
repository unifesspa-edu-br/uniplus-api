namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;

/// <summary>Consulta da conta de uma pessoa pelo CPF, para quem vai incluí-la na portaria.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/portarias/{portariaId:guid}")]
public sealed class ConsultaDeContaDaPortariaController(IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Procura a conta pelo CPF, para incluir a pessoa na portaria.</summary>
    /// <remarks>
    /// Devolve o nome da conta e o CPF informado, sem o e-mail. Conta sem e-mail institucional é recusada. Cada pessoa tem um
    /// limite de consultas por hora.
    /// </remarks>
    [HttpPost("consulta-de-conta")]
    [EndpointName("ConsultarContaParaPortaria")]
    [VendorMediaType(Resource = "conta-para-portaria", Versions = [1])]
    [Consumes("application/json")]
    [RequestSizeLimit(ConsultaDeContaHttp.LimiteDoCorpoEmBytes)]
    [CorpoJson(typeof(PedidoDeConsultaDeConta))]
    [EmiteHeader("Cache-Control", ConsultaDeContaHttp.DescricaoDoCacheControl)]
    [EmiteHeader("Retry-After", ConsultaDeContaHttp.DescricaoDoRetryAfter, Status = "429", Inteiro = true)]
    [ProducesResponseType(typeof(ContaParaPortariaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge, Description = ConsultaDeContaHttp.DescricaoDoCorpoAcimaDoLimite)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> Consultar(Guid processoSeletivoId, Guid portariaId, CancellationToken cancellationToken)
    {
        ConsultarContaParaPortariaQuery consulta = new(processoSeletivoId, portariaId, ConsultaDeContaHttp.LeitorDoCorpo(Request));

        return ConsultaDeContaHttp.ResponderAsync(this, () => consultas.Send(consulta, cancellationToken), dto => Ok(dto), mapper);
    }
}
