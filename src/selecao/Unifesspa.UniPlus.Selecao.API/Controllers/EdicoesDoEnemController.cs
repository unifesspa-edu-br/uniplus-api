namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.DTOs.NotasDoEnem;
using Application.Queries.NotasDoEnem;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

[ApiController]
[Authorize]
public sealed class EdicoesDoEnemController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    [HttpGet("processos-seletivos/{processoSeletivoId:guid}/etapas/{etapaId:guid}/edicoes-do-enem")]
    [EndpointName("ListarEdicoesDoEnem")]
    [ExigePermissaoNoProcesso(PermissaoSelecao.EnviosInepGerar, ParametroDaRota = RotaDoProcesso.ParametroAninhado)]
    [VendorMediaType(Resource = "edicao-do-enem", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<EdicaoDoEnemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ListarEdicoes(Guid processoSeletivoId, Guid etapaId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<EdicaoDoEnemDto>> resultado = await queryBus.Send(
            new ListarEdicoesDoEnemQuery(processoSeletivoId, etapaId), cancellationToken).ConfigureAwait(false);
        Response.Headers.CacheControl = "no-store";
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }
}
