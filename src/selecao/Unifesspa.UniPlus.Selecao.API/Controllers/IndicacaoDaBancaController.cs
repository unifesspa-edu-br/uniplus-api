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
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;

/// <summary>A indicação, pela unidade, da banca de cada pessoa convocada, quando o sistema não a escolhe.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}")]
public sealed class IndicacaoDaBancaController(IQueryBus queryBus, ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    private const int LimiteDoCorpoDaConsultaEmBytes = 4096;

    /// <summary>
    /// Relaciona as pessoas convocadas nas chamadas da fase que passam por uma análise, com a situação de cada uma. É POST para o que
    /// se procura não ir no endereço; só lê, além de registrar o acesso. Siga o cabeçalho <c>Link</c> repetindo o mesmo corpo. Com
    /// <c>include_total=true</c>, traz em <c>X-Total-Count</c> o total da relação já filtrada.
    /// </summary>
    [HttpPost("convocacoes-da-analise/consulta")]
    [EndpointName("ListarConvocacoesDaAnalise")]
    [ExigeIndicacaoDeBanca]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "convocacao-da-analise", Versions = [1])]
    [Consumes("application/json")]
    [RequestSizeLimit(LimiteDoCorpoDaConsultaEmBytes)]
    [ProducesResponseType(typeof(IEnumerable<ConvocacaoDaAnaliseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid faseId,
        [FromCursor("convocacoes-da-analise", "processoSeletivoId", "faseId", RequireUserBinding = true)] PageRequest page,
        [FromBody] ConsultarConvocacoesDaAnaliseRequest request, [FromQuery(Name = "include_total")] bool incluirTotal,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(request);
        Result<PaginaDeConvocacoesDaAnalise> lista = await queryBus.Send(new ListarConvocacoesDaAnaliseQuery(
            ExigeIndicacaoDeBancaAttribute.FaseAutorizada(HttpContext), request.ComoFiltros(),
            new(page.AfterId, page.AfterSortKey, page.Limit, page.Direction), incluirTotal), cancellationToken).ConfigureAwait(false);
        return lista.IsFailure
            ? lista.ToActionResult(mapper)
            : await this.OkPaginatedAsync(lista.Value!.Itens, lista.Value.Anterior, lista.Value.Proximo, page, lista.Value.Total,
                cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// As quantidades por situação das pessoas convocadas de uma análise e o que os filtros da relação oferecem. Segue a chamada, a
    /// banca, a modalidade, o curso e a cidade; não segue a situação.
    /// </summary>
    [HttpGet("convocacoes-da-analise/resumo")]
    [EndpointName("ObterResumoDasConvocacoesDaAnalise")]
    [ExigeIndicacaoDeBanca]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "resumo-das-convocacoes-da-analise", Versions = [1])]
    [ProducesResponseType(typeof(ResumoDasConvocacoesDaAnaliseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Resumir(Guid processoSeletivoId, Guid faseId,
        [FromQuery] PedidoDoResumoDasConvocacoes pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<ResumoDasConvocacoesDaAnaliseDto> resumo = await queryBus.Send(new ObterResumoDasConvocacoesDaAnaliseQuery(
            ExigeIndicacaoDeBancaAttribute.FaseAutorizada(HttpContext), pedido.ComoFiltros()), cancellationToken).ConfigureAwait(false);
        return resumo.IsSuccess ? Ok(resumo.Value) : resumo.ToActionResult(mapper);
    }

    /// <summary>Indica a banca de uma ou várias pessoas numa análise, todas ou nenhuma. Não troca a banca de quem já tem.</summary>
    [HttpPost("chamadas/{chamadaId:guid}/indicacoes-de-banca")]
    [EndpointName("IndicarBanca")]
    [ExigeIndicacaoDeBanca]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "indicacao-de-banca", Versions = [1])]
    [ProducesResponseType(typeof(BancaIndicadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Indicar(Guid processoSeletivoId, Guid faseId, Guid chamadaId,
        [FromBody] IndicarBancaRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<BancaIndicadaDto> resultado = await commandBus.Send(new IndicarBancaCommand(
            ExigeIndicacaoDeBancaAttribute.ChamadaAutorizada(HttpContext), request.AnaliseId, request.BancaId, request.ConvocacaoIds),
            cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? StatusCode(StatusCodes.Status201Created, resultado.Value) : resultado.ToActionResult(mapper);
    }
}
