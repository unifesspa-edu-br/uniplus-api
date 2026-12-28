namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

/// <summary>Os recursos da fase que aguardam banca.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}")]
public sealed class RecursosSemBancaController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Relaciona os recursos da fase que aguardam banca e o que a unidade pode fazer com cada um. Siga o cabeçalho
    /// <c>Link</c>; com <c>include_total=true</c>, traz o total em <c>X-Total-Count</c>. O acesso às inscrições mostradas fica registrado.
    /// </summary>
    [HttpGet("recursos-sem-banca")]
    [EndpointName("ListarRecursosSemBanca")]
    [ExigeRecursosSemBanca]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recurso-sem-banca", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<RecursoSemBancaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid faseId,
        [FromCursor("recursos-sem-banca", "processoSeletivoId", "faseId", RequireUserBinding = true)] PageRequest page,
        [FromQuery(Name = "include_total")] bool incluirTotal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        Result<PaginaDeRecursosSemBanca> lista = await queryBus.Send(new ListarRecursosSemBancaQuery(
            ExigeRecursosSemBancaAttribute.FaseAutorizada(HttpContext),
            new(page.AfterId, page.AfterSortKey, page.Limit, page.Direction), incluirTotal), cancellationToken).ConfigureAwait(false);
        return lista.IsFailure ? lista.ToActionResult(mapper)
            : await this.OkPaginatedAsync(lista.Value!.Itens, lista.Value.Anterior, lista.Value.Proximo, page, lista.Value.Total,
                cancellationToken).ConfigureAwait(false);
    }
}
