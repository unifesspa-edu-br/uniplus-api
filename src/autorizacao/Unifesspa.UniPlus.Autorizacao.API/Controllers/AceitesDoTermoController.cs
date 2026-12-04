namespace Unifesspa.UniPlus.Autorizacao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Termos;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.AceitesPendentes;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Kernel.Results;

[ApiController]
[Authorize]
public sealed class AceitesDoTermoController(ICommandBus comandos, IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    private const string MidiaPendente = "application/vnd.uniplus.aceite-pendente.v1+json";

    [HttpGet("aceites-pendentes")]
    [EndpointName("ListarAceitesPendentes")]
    [VendorMediaType(Resource = "aceite-pendente", Versions = [1])]
    [Produces(MidiaPendente)]
    [ProducesResponseType(typeof(IReadOnlyList<AceitePendenteDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarAceitesPendentes(CancellationToken cancellationToken)
    {
        IList<MediaTypeHeaderValue> aceitos = Request.GetTypedHeaders().Accept ?? [];
        if (!aceitos.Any(static valor => string.Equals(valor.MediaType.Value, MidiaPendente, StringComparison.OrdinalIgnoreCase) && valor.Quality is not 0))
        {
            return Problem(statusCode: StatusCodes.Status406NotAcceptable);
        }
        Result<IReadOnlyList<AceitePendenteDto>> resultado = await consultas.Send(new ListarAceitesPendentesQuery(), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    [HttpPost("termos-de-responsabilidade/versoes/{id:guid}/aceites")]
    [EndpointName("AceitarVersaoDoTermoDeResponsabilidade")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(AceiteDoTermoNoUsoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AceitarVersaoDoTermoDeResponsabilidade(Guid id, CancellationToken cancellationToken)
    {
        Result<AceiteDoTermoNoUsoDto> resultado = await comandos.Send(new AceitarTermoDeConfidencialidadeNoUsoCommand(id), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? StatusCode(StatusCodes.Status201Created, resultado.Value) : resultado.ToActionResult(mapper);
    }
}
