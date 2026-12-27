namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

/// <summary>Encaminhamento dos recursos de um julgamento.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/julgamentos-de-recurso/{julgamentoId:guid}")]
public sealed class EncaminhamentoDosRecursosController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Encaminha os recursos à banca escolhida pelo sistema.</summary>
    [HttpPost("encaminhamentos")]
    [EndpointName("EncaminharRecurso")]
    [ExigeEncaminhamentoDoRecurso]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Encaminhar(Guid processoSeletivoId, Guid julgamentoId, CancellationToken cancellationToken)
    {
        Result resultado = await commandBus.Send(new EncaminharRecursoCommand(
            ExigeEncaminhamentoDoRecursoAttribute.JulgamentoAutorizado(HttpContext)), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }

    /// <summary>Indica a banca que julgará os recursos.</summary>
    [HttpPost("indicacoes-de-banca")]
    [EndpointName("IndicarBancaDoRecurso")]
    [ExigeEncaminhamentoDoRecurso]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Indicar(Guid processoSeletivoId, Guid julgamentoId,
        [FromBody] IndicarBancaDoRecursoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result resultado = await commandBus.Send(new IndicarBancaDoRecursoCommand(
            ExigeEncaminhamentoDoRecursoAttribute.JulgamentoAutorizado(HttpContext), request.BancaId), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }
}
