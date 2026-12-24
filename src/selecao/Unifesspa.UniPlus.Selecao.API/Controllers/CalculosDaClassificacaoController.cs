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
    /// Lista os cálculos da classificação registrados para o item do edital, de todos os ciclos, do mais recente ao mais antigo. O vigente
    /// pode não estar na página pedida.
    /// </summary>
    [HttpGet]
    [EndpointName("ListarCalculosDaClassificacao")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.ClassificacaoConsultar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "calculo-da-classificacao-do-item", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<CalculoDaClassificacaoDoItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid produtoId,
        [FromCursor("calculos-da-classificacao", "processoSeletivoId", "produtoId")] PageRequest page,
        [FromQuery(Name = "include_total")] bool incluirTotal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        Result<PaginaDeCalculosDaClassificacao> resultado = await queryBus.Send(new ListarCalculosDaClassificacaoQuery(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext),
            new(page.AfterId, page.AfterSortKey, page.Limit, page.Direction), incluirTotal), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } pagina
            ? await this.OkPaginatedAsync(pagina.Itens, pagina.Anterior, pagina.Proximo, page, pagina.Total, cancellationToken).ConfigureAwait(false)
            : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Diz se o item do edital tem cálculo da classificação, se ele ainda corresponde aos dados de agora e o que impede calcular. Pode levar
    /// segundos, porque relê todas as inscrições.
    /// </summary>
    [HttpGet("situacao")]
    [EndpointName("ObterSituacaoDaClassificacao")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.ClassificacaoConsultar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "situacao-do-calculo-da-classificacao", Versions = [1])]
    [ProducesResponseType(typeof(SituacaoDaClassificacaoDoItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterSituacao(Guid processoSeletivoId, Guid produtoId, CancellationToken cancellationToken)
    {
        Result<SituacaoDaClassificacaoDoItemDto> resultado = await queryBus.Send(new ObterSituacaoDaClassificacaoQuery(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext)), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } situacao ? Ok(situacao.ComCodigosPublicos(mapper)) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Detalha um cálculo da classificação registrado, com as quantidades por curso e modalidade. Não identifica nenhuma inscrição.
    /// </summary>
    [HttpGet("{calculoId:guid}")]
    [EndpointName("ObterCalculoDaClassificacao")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.ClassificacaoConsultar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "detalhe-do-calculo-da-classificacao", Versions = [1])]
    [ProducesResponseType(typeof(DetalheDoCalculoDaClassificacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Obter(Guid processoSeletivoId, Guid produtoId, Guid calculoId, CancellationToken cancellationToken)
    {
        Result<DetalheDoCalculoDaClassificacaoDto> resultado = await queryBus.Send(new ObterCalculoDaClassificacaoQuery(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext), calculoId), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } calculo ? Ok(calculo) : resultado.ToActionResult(mapper);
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
