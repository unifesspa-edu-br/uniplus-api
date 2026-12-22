namespace Unifesspa.UniPlus.Ingresso.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Ingresso.API.Authorization;
using Unifesspa.UniPlus.Ingresso.API.Contracts;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Chamadas das fases de um processo seletivo.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/chamadas")]
public sealed class ChamadasController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Publica a chamada com a lista de convocados, que entra inteira ou não entra.</summary>
    [HttpPost]
    [EndpointName("PublicarChamada")]
    [ExigePermissaoNaFase(PermissaoIngresso.ChamadasPublicar)]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "chamada", Versions = [1])]
    [ProducesResponseType(typeof(ChamadaPublicadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Publicar(
        Guid processoSeletivoId, Guid faseId, [FromBody] PublicarChamadaRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<ChamadaPublicadaDto> resultado = await commandBus
            .Send(request.ParaComando(processoSeletivoId, faseId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsFailure
            ? resultado.ToActionResult(mapper)
            : StatusCode(StatusCodes.Status201Created, resultado.Value);
    }

    /// <summary>Adia o fim do envio de uma chamada publicada, enquanto o envio não terminou.</summary>
    [HttpPost("{chamadaId:guid}/prorrogacoes")]
    [EndpointName("ProrrogarChamada")]
    [ExigePermissaoNaFase(PermissaoIngresso.ChamadasPublicar)]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "prorrogacao-da-chamada", Versions = [1])]
    [ProducesResponseType(typeof(ChamadaProrrogadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Prorrogar(
        Guid processoSeletivoId, Guid faseId, Guid chamadaId, [FromBody] ProrrogarChamadaRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<ChamadaProrrogadaDto> resultado = await commandBus
            .Send(request.ParaComando(processoSeletivoId, faseId, chamadaId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsFailure
            ? resultado.ToActionResult(mapper)
            : StatusCode(StatusCodes.Status201Created, resultado.Value);
    }
}
