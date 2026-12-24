namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Queries.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a banca que avalia a classificação consulta para dar os pareceres.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/bancas/{bancaId:guid}/pareceres-da-classificacao")]
public sealed class ConsultaDosPareceresDaClassificacaoController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Mostra, para cada resultado da classificação da fase, a situação do cálculo e dos pareceres.</summary>
    /// <remarks>Não confere se os dados das inscrições mudaram depois do cálculo.</remarks>
    [HttpGet("situacao")]
    [EndpointName("ObterSituacaoDosPareceresDaClassificacao")]
    [ExigeAtoDaBancaDaClassificacao]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "situacao-dos-pareceres-da-classificacao", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<SituacaoDosPareceresDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObterSituacao(Guid processoSeletivoId, Guid faseId, Guid bancaId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<SituacaoDosPareceresDto>> resultado = await queryBus.Send(
            new ObterSituacaoDosPareceresQuery(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext)), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return resultado.ToActionResult(mapper);
        Response.Headers.CacheControl = "no-store";
        return Ok(resultado.Value!.Select(situacao => situacao.ComCodigosPublicos(mapper)).ToArray());
    }

    /// <summary>
    /// Lista as inscrições de um cálculo que a banca avalia, com o número, o nome, o resultado calculado em cada curso e o parecer de cada
    /// uma.
    /// </summary>
    [HttpGet]
    [EndpointName("ListarPareceresDaClassificacao")]
    [ExigeAtoDaBancaDaClassificacao]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "inscricao-com-parecer-da-classificacao", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<InscricaoComParecerDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid faseId, Guid bancaId,
        [FromCursor("pareceres-da-classificacao", "processoSeletivoId", "faseId", "bancaId")] PageRequest page,
        [FromQuery] PedidoDosPareceres pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(page);
        Result<PedidoDeConsulta> consulta = Consulta(processoSeletivoId, pedido, page);
        if (consulta.IsFailure) return consulta.ToActionResult(mapper);
        Result<PaginaDaConsulta<InscricaoComParecerDto>> resultado = await queryBus.Send(
            new ListarInscricoesComParecerQuery(consulta.Value!), cancellationToken).ConfigureAwait(false);
        return await ResponderAsync(resultado, page, pedido.IncluirTotal, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Lista só os identificadores das mesmas inscrições, até mil por página, para um parecer em conjunto.</summary>
    [HttpGet("identificadores")]
    [EndpointName("ListarIdentificadoresDosPareceresDaClassificacao")]
    [ExigeAtoDaBancaDaClassificacao]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "identificador-da-inscricao-com-parecer", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<IdentificadorDaInscricaoAvaliadaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListarIdentificadores(Guid processoSeletivoId, Guid faseId, Guid bancaId,
        [FromCursor("identificadores-dos-pareceres-da-classificacao", "processoSeletivoId", "faseId", "bancaId", LimiteMaximo = InscricoesDoPedidoDeParecer.Limite)] PageRequest page,
        [FromQuery] PedidoDosPareceres pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(page);
        if (page.AfterId is null && string.IsNullOrWhiteSpace(Request.Query["limit"].FirstOrDefault())) page = page with { Limit = InscricoesDoPedidoDeParecer.Limite };
        Result<PedidoDeConsulta> consulta = Consulta(processoSeletivoId, pedido, page);
        if (consulta.IsFailure) return consulta.ToActionResult(mapper);
        Result<PaginaDaConsulta<IdentificadorDaInscricaoAvaliadaDto>> resultado = await queryBus.Send(
            new ListarIdentificadoresComParecerQuery(consulta.Value!), cancellationToken).ConfigureAwait(false);
        return await ResponderAsync(resultado, page, pedido.IncluirTotal, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Mostra uma inscrição que a banca avalia, com as edições do ENEM de cada curso e o texto complementar do parecer.</summary>
    /// <remarks>
    /// O parecer vem com o texto, seja qual for a banca que o deu. A inscrição que a banca não avalia tem a mesma resposta de algo que não
    /// existe.
    /// </remarks>
    [HttpGet("{inscricaoId:guid}")]
    [EndpointName("RelerParecerDaClassificacao")]
    [ExigeAtoDaBancaDaClassificacao]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "parecer-da-classificacao", Versions = [1])]
    [ProducesResponseType(typeof(ParecerRelidoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Reler(Guid processoSeletivoId, Guid faseId, Guid bancaId, Guid inscricaoId,
        [FromQuery(Name = "calculoId")] Guid calculoId, CancellationToken cancellationToken)
    {
        Result<ParecerRelidoDto> resultado = await queryBus.Send(new RelerParecerQuery(
            new(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), calculoId, inscricaoId)), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return resultado.ToActionResult(mapper);
        Response.Headers.CacheControl = "no-store";
        return Ok(resultado.Value);
    }

    private Result<PedidoDeConsulta> Consulta(Guid processoSeletivoId, PedidoDosPareceres pedido, PageRequest page)
    {
        Result<FiltroDosPareceres> filtro = FiltroPedidoDosPareceres.Resolver(pedido.Sentido, pedido.SituacaoDoParecer, pedido.GrupoDeCausas);
        return filtro.IsSuccess
            ? Result<PedidoDeConsulta>.Success(new(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), pedido.CalculoId, filtro.Value!,
                new PedidoDaPaginaEmMemoria(page.AfterId, page.AfterSortKey, page.Limit, page.Direction)))
            : Result<PedidoDeConsulta>.ValidationFailure(filtro.Errors);
    }

    private async Task<IActionResult> ResponderAsync<TItem>(
        Result<PaginaDaConsulta<TItem>> resultado, PageRequest page, bool incluirTotal, CancellationToken cancellationToken)
    {
        if (resultado.IsFailure) return resultado.ToActionResult(mapper);
        PaginaDaConsulta<TItem> pagina = resultado.Value!;
        Response.Headers.CacheControl = "no-store";
        return await this.OkPaginatedAsync(pagina.Itens, pagina.Anterior, pagina.Proximo, page,
            total: incluirTotal ? pagina.Total : null, cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
