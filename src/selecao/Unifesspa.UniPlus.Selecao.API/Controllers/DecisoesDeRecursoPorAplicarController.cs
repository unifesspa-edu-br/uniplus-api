namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.Application.Commands.CalculosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

/// <summary>Decisões de recurso sobre nota ainda não processadas.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/produtos-previstos/{produtoId:guid}/calculos-da-classificacao/decisoes-de-recurso-por-aplicar")]
public sealed class DecisoesDeRecursoPorAplicarController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Lista as decisões de recurso sobre nota ainda não processadas, da mais antiga para a mais recente.</summary>
    [HttpGet]
    [EndpointName("ListarDecisoesDeRecursoPorAplicar")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.ClassificacaoConsultar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "decisao-de-recurso-por-aplicar", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<DecisaoDeRecursoPorAplicarDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid produtoId,
        [FromCursor("decisoes-de-recurso-por-aplicar", "processoSeletivoId", "produtoId")] PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        Result<PaginaDeDecisoesDeRecursoPorAplicar> resultado = await queryBus.Send(new ListarDecisoesDeRecursoPorAplicarQuery(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext),
            new(page.AfterId, page.AfterSortKey, page.Limit, page.Direction)), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } pagina
            ? await this.OkPaginatedAsync(pagina.Itens, pagina.Anterior, pagina.Proximo, page, null, cancellationToken).ConfigureAwait(false)
            : resultado.ToActionResult(mapper);
    }

    /// <summary>Reenvia uma decisão de recurso para aplicação à nota.</summary>
    [HttpPost("{decisaoId:guid}/reenvios")]
    [EndpointName("ReenviarDecisaoDeRecurso")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.ClassificacaoCalcular)]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "reenvio-da-decisao-de-recurso", Versions = [1])]
    [ProducesResponseType(typeof(ReenvioDaDecisaoSobreNotaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reenviar(Guid processoSeletivoId, Guid produtoId, Guid decisaoId, CancellationToken cancellationToken)
    {
        Result<ReenvioDaDecisaoSobreNotaDto> resultado = await commandBus.Send(new ReenviarDecisaoSobreNotaCommand(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext), decisaoId), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } reenvio ? Ok(reenvio) : resultado.ToActionResult(mapper);
    }
}
