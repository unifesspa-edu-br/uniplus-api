namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

/// <summary>Designações da pessoa autenticada.</summary>
[ApiController]
[Authorize]
public sealed class MinhasDesignacoesController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Lista as designações da própria conta.</summary>
    [HttpGet("minhas-designacoes")]
    [EndpointName("ListarMinhasDesignacoes")]
    [VendorMediaType(Resource = "minhas-designacoes", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<MinhaDesignacaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Result<IReadOnlyList<MinhaDesignacaoDto>> resultado = await queryBus.Send(new ListarMinhasDesignacoesQuery(), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }
}
