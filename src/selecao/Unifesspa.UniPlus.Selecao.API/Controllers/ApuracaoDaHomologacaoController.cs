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
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

/// <summary>Consulta a apuração das inscrições da banca.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/bancas/{bancaId:guid}")]
public sealed class ApuracaoDaHomologacaoController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Lista a apuração das inscrições.</summary>
    [HttpGet("apuracao-da-homologacao")]
    [EndpointName("ConsultarApuracaoDaHomologacao")]
    [ExigeAtoDaBancaDaHomologacao]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "apuracao-da-homologacao", Versions = [1])]
    [EmiteHeader("X-Versao-Regente-Id", "Identificador da versão regente.")]
    [EmiteHeader("X-Ciclo-Do-Item", "Ciclo do item.", Inteiro = true)]
    [EmiteHeader("X-Resultado-Publicado", "Indica se o resultado do ciclo está publicado.")]
    [ProducesResponseType(typeof(IEnumerable<ApuracaoDaInscricaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Consultar(Guid processoSeletivoId, Guid faseId, Guid bancaId,
        [FromCursor("apuracao-da-homologacao", "processoSeletivoId", "faseId", "bancaId")] PageRequest page,
        [FromQuery] PedidoDaApuracao pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(page);
        Result<FiltroDaApuracao> filtro = FiltroPedidoDaApuracao.Resolver(pedido.Sugestao, pedido.SituacaoDoParecer, pedido.NumeroDaInscricao);
        if (filtro.IsFailure) return filtro.ToActionResult(mapper);
        Result<ConsultarApuracaoDaHomologacaoResult> resultado = await queryBus.Send(
            new ConsultarApuracaoDaHomologacaoQuery(processoSeletivoId, faseId, bancaId, AtoDaBancaNaRequisicao.Ato(HttpContext),
                filtro.Value!, new PedidoDaPaginaDaApuracao(page.AfterId, page.AfterSortKey, page.Limit, page.Direction)), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return resultado.ToActionResult(mapper);
        return await ResponderAsync(resultado.Value!, page, pedido.IncluirTotal, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Lista os identificadores das inscrições apuradas.</summary>
    [HttpGet("apuracao-da-homologacao/identificadores")]
    [EndpointName("ListarIdentificadoresDaApuracaoDaHomologacao")]
    [ExigeAtoDaBancaDaHomologacao]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "identificador-da-inscricao-na-apuracao", Versions = [1])]
    [EmiteHeader("X-Versao-Regente-Id", "Identificador da versão regente.")]
    [EmiteHeader("X-Ciclo-Do-Item", "Ciclo do item.", Inteiro = true)]
    [EmiteHeader("X-Resultado-Publicado", "Indica se o resultado do ciclo está publicado.")]
    [ProducesResponseType(typeof(IEnumerable<IdentificadorDaInscricaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ListarIdentificadores(Guid processoSeletivoId, Guid faseId, Guid bancaId,
        [FromCursor("identificadores-da-apuracao-da-homologacao", "processoSeletivoId", "faseId", "bancaId", LimiteMaximo = 1000)] PageRequest page,
        [FromQuery] PedidoDaApuracao pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(page);
        Result<FiltroDaApuracao> filtro = FiltroPedidoDaApuracao.Resolver(pedido.Sugestao, pedido.SituacaoDoParecer, pedido.NumeroDaInscricao);
        if (filtro.IsFailure) return filtro.ToActionResult(mapper);
        if (page.AfterId is null && string.IsNullOrWhiteSpace(Request.Query["limit"].FirstOrDefault())) page = page with { Limit = 1000 };
        Result<ListarIdentificadoresDaApuracaoResult> resultado = await queryBus.Send(
            new ListarIdentificadoresDaApuracaoQuery(processoSeletivoId, faseId, bancaId, AtoDaBancaNaRequisicao.Ato(HttpContext),
                filtro.Value!, new PedidoDaPaginaDaApuracao(page.AfterId, page.AfterSortKey, page.Limit, page.Direction)), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return resultado.ToActionResult(mapper);
        return await ResponderIdentificadoresAsync(resultado.Value!, page, pedido.IncluirTotal, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IActionResult> ResponderIdentificadoresAsync(ListarIdentificadoresDaApuracaoResult pagina, PageRequest page,
        bool incluirTotal, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-Versao-Regente-Id"] = pagina.VersaoRegenteId.ToString();
        Response.Headers["X-Ciclo-Do-Item"] = pagina.Ciclo.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Response.Headers["X-Resultado-Publicado"] = pagina.ResultadoPublicado ? "true" : "false";
        return await this.OkPaginatedAsync(pagina.Itens, pagina.Anterior, pagina.Proximo, page,
            total: incluirTotal ? pagina.Total : null, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task<IActionResult> ResponderAsync(ConsultarApuracaoDaHomologacaoResult pagina, PageRequest page,
        bool incluirTotal, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-Versao-Regente-Id"] = pagina.VersaoRegenteId.ToString();
        Response.Headers["X-Ciclo-Do-Item"] = pagina.Ciclo.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Response.Headers["X-Resultado-Publicado"] = pagina.ResultadoPublicado ? "true" : "false";
        return await this.OkPaginatedAsync(pagina.Itens, pagina.Anterior, pagina.Proximo, page,
            total: incluirTotal ? pagina.Total : null, cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
