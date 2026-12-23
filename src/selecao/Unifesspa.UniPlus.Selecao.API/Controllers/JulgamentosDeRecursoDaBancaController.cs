namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

/// <summary>Consulta os julgamentos de recurso da banca.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/bancas/{bancaId:guid}")]
public sealed class JulgamentosDeRecursoDaBancaController(IQueryBus queryBus) : ControllerBase
{
    /// <summary>
    /// Lista os julgamentos de recurso encaminhados à banca, decididos ou não, ordenados pelo identificador. O julgamento que foi
    /// encaminhado depois a outra banca sai da lista desta.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="page">A página pedida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpGet("julgamentos-de-recurso")]
    [EndpointName("ListarJulgamentosDeRecursoDaBanca")]
    [ExigeAtoDaBancaDeRecurso]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "julgamento-de-recurso-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<JulgamentoDeRecursoDaBancaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid faseId, Guid bancaId,
        [FromCursor("julgamentos-de-recurso-da-banca", "processoSeletivoId", "faseId", "bancaId")] PageRequest page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ListarJulgamentosDeRecursoDaBancaResult resultado = await queryBus.Send(
            new ListarJulgamentosDeRecursoDaBancaQuery(processoSeletivoId, bancaId, page.AfterSortKey, page.AfterId, page.Limit, page.Direction),
            cancellationToken).ConfigureAwait(false);
        return await this.OkPaginatedAsync(resultado.Items, resultado.Anterior, resultado.Proximo, page, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }
}
