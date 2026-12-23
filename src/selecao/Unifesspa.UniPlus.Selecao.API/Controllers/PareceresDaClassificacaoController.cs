namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Pareceres da banca sobre a classificação calculada.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/bancas/{bancaId:guid}")]
public sealed class PareceresDaClassificacaoController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Registra o parecer da banca sobre o resultado de uma ou mais inscrições num cálculo da classificação.</summary>
    [HttpPost("pareceres-da-classificacao")]
    [EndpointName("EmitirPareceresDaClassificacao")]
    [ExigeAtoDaBancaDaClassificacao]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "parecer-da-classificacao", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDosPareceresDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Emitir(Guid processoSeletivoId, Guid faseId, Guid bancaId,
        [FromBody] EmitirPareceresDaClassificacaoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        EmitirPareceresDaClassificacaoCommand comando = new(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), request.CalculoId,
            new PedidoDoParecer(request.InscricaoIds, request.MotivoId, request.ItensDescumpridos, request.TextoComplementar));
        Result<ReciboDosPareceresDto> resultado = await commandBus.Send(comando, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(mapper);
        }
        Response.Headers.CacheControl = "no-store";
        return Ok(resultado.Value);
    }
}
