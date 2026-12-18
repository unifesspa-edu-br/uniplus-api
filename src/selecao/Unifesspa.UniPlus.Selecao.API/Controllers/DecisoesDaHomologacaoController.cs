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
using Unifesspa.UniPlus.Selecao.Application.Commands.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;

/// <summary>Decisões da banca sobre a homologação das inscrições.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/bancas/{bancaId:guid}")]
public sealed class DecisoesDaHomologacaoController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Registra o parecer da banca sobre as inscrições.</summary>
    [HttpPost("decisoes-da-homologacao")]
    [EndpointName("DecidirHomologacaoDasInscricoes")]
    [ExigeAtoDaBancaDaHomologacao]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "decisao-da-homologacao", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDasDecisoesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Decidir(Guid processoSeletivoId, Guid faseId, Guid bancaId,
        [FromBody] DecidirHomologacaoDasInscricoesRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var comando = new DecidirHomologacaoDasInscricoesCommand(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext),
            request.Resultado, request.MotivoId, request.InscricaoIds, request.TextoComplementar);
        Result<ReciboDasDecisoesDto> resultado = await commandBus.Send(comando, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(mapper);
        }
        Response.Headers.CacheControl = "no-store";
        return Ok(resultado.Value);
    }
}
