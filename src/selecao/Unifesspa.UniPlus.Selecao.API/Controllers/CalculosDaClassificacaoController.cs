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
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.CalculosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O cálculo da classificação das inscrições para um item do edital.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/produtos-previstos/{produtoId:guid}/calculos-da-classificacao")]
public sealed class CalculosDaClassificacaoController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Calcula a classificação e a registra. Se nada mudou desde o último cálculo deste item do edital, responde 200 com o que já existe;
    /// se algo impede o cálculo, responde com todas as causas e não grava nada.
    /// </summary>
    [HttpPost]
    [EndpointName("CalcularClassificacao")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.ClassificacaoCalcular)]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "calculo-da-classificacao", Versions = [1])]
    [ProducesResponseType(typeof(CalculoDaClassificacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CalculoDaClassificacaoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Calcular(Guid processoSeletivoId, Guid produtoId, CancellationToken cancellationToken)
    {
        Result<RegistroDaClassificacao> resultado = await commandBus.Send(new CalcularClassificacaoCommand(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext)), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } registro
            ? StatusCode(registro.Novo ? StatusCodes.Status201Created : StatusCodes.Status200OK, registro.Calculo)
            : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Lista as inscrições que impedem o cálculo da classificação por uma causa. Pode ser consultada antes de pedir o cálculo, depois
    /// do fim das inscrições. A lista vazia diz que ninguém tem aquela pendência.
    /// </summary>
    [HttpGet("pendencias")]
    [EndpointName("ListarPendenciasDoCalculoDaClassificacao")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.ClassificacaoConsultar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "pendencia-do-calculo-da-classificacao", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<PendenciaDaInscricaoNoCalculoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ListarPendencias(Guid processoSeletivoId, Guid produtoId,
        [FromCursor("pendencias-do-calculo-da-classificacao", "processoSeletivoId", "produtoId", LimiteMaximo = 1000)] PageRequest page,
        [FromQuery] PedidoDasPendenciasDoCalculo pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(page);
        Result<CausaDaPendenciaDoCalculo> causa = CausaPedidaDaPendencia.Ler(pedido.Causa);
        if (causa.IsFailure) return causa.ToActionResult(mapper);
        Result<PaginaDePendenciasDoCalculo> resultado = await queryBus.Send(new ListarPendenciasDoCalculoQuery(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext), causa.Value,
            new(page.AfterId, page.AfterSortKey, page.Limit, page.Direction)), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return resultado.ToActionResult(mapper);
        PaginaDePendenciasDoCalculo pagina = resultado.Value!;
        return await this.OkPaginatedAsync(pagina.Itens, pagina.Anterior, pagina.Proximo, page,
            total: pedido.IncluirTotal ? pagina.Total : null, cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
