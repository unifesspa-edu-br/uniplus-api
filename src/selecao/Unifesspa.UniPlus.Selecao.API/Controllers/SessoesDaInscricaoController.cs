namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;

/// <summary>As sessões das bancas em que a própria pessoa inscrita participa.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{id:guid}/inscricao/sessoes-da-banca")]
public sealed class SessoesDaInscricaoController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Lista as sessões da própria pessoa, por início; vazia quando não há nenhuma.</summary>
    [HttpGet]
    [EndpointName("ListarSessoesDaInscricao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "sessao-da-inscricao", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<SessaoDaInscricaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(Guid id, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<SessaoDaInscricaoDto>> sessoes = await queryBus.Send(new ListarSessoesDaInscricaoQuery(id), cancellationToken).ConfigureAwait(false);
        return sessoes.IsSuccess ? Ok(sessoes.Value) : sessoes.ToActionResult(mapper);
    }
}
