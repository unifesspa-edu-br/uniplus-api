namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.Queries.ConvocadosDaBiopsicossocial;

/// <summary>Os convocados para a avaliação biopsicossocial, com a deficiência informada, para quem integra a banca que a faz.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}")]
public sealed class ConvocadosDaBiopsicossocialController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    private const int LimiteDoCorpoDaConsultaEmBytes = 1024;

    /// <summary>
    /// As chamadas publicadas que têm convocados para a avaliação biopsicossocial, na ordem do número. Só elas valem nas demais consultas.
    /// </summary>
    [HttpGet("convocados-da-avaliacao-biopsicossocial/chamadas")]
    [EndpointName("ListarChamadasDaAvaliacaoBiopsicossocial")]
    [ExigeConsultaDosConvocadosDaBiopsicossocial]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "chamadas-da-avaliacao-biopsicossocial", Versions = [1])]
    [ProducesResponseType(typeof(ChamadasDaBiopsicossocialDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListarChamadas(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        Result<ChamadasDaBiopsicossocialDto> chamadas = await queryBus.Send(
            new ListarChamadasDaBiopsicossocialQuery(processoSeletivoId), cancellationToken).ConfigureAwait(false);
        return chamadas.IsSuccess ? Ok(chamadas.Value) : chamadas.ToActionResult(mapper);
    }

    /// <summary>
    /// Quantas pessoas foram convocadas na chamada para a avaliação biopsicossocial e quantas informaram cada tipo de deficiência, com as
    /// opções dos filtros da relação. É sempre da chamada inteira.
    /// </summary>
    [HttpGet("chamadas/{chamadaId:guid}/convocados-da-avaliacao-biopsicossocial/resumo")]
    [EndpointName("ObterResumoDosConvocadosDaAvaliacaoBiopsicossocial")]
    [ExigeConsultaDosConvocadosDaBiopsicossocial]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "resumo-dos-convocados-da-avaliacao-biopsicossocial", Versions = [1])]
    [ProducesResponseType(typeof(ResumoDosConvocadosDaBiopsicossocialDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Resumir(Guid processoSeletivoId, Guid chamadaId, CancellationToken cancellationToken)
    {
        Result<ResumoDosConvocadosDaBiopsicossocialDto> resumo = await queryBus.Send(new ObterResumoDosConvocadosDaBiopsicossocialQuery(
            ExigeConsultaDosConvocadosDaBiopsicossocialAttribute.ChamadaAutorizada(HttpContext)), cancellationToken).ConfigureAwait(false);
        return resumo.IsSuccess ? Ok(resumo.Value) : resumo.ToActionResult(mapper);
    }

    /// <summary>
    /// Relaciona os convocados da chamada para a avaliação biopsicossocial, tenham ou não concluído o envio, na ordem da convocação. É
    /// POST para o que se procura não ir no endereço; só lê, além de registrar o acesso. Siga o cabeçalho <c>Link</c> repetindo o mesmo
    /// corpo. Com <c>include_total=true</c>, traz em <c>X-Total-Count</c> o total da relação já filtrada.
    /// </summary>
    [HttpPost("chamadas/{chamadaId:guid}/convocados-da-avaliacao-biopsicossocial/consulta")]
    [EndpointName("ListarConvocadosDaAvaliacaoBiopsicossocial")]
    [ExigeConsultaDosConvocadosDaBiopsicossocial]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "convocado-da-avaliacao-biopsicossocial", Versions = [1])]
    [Consumes("application/json")]
    [RequestSizeLimit(LimiteDoCorpoDaConsultaEmBytes)]
    [ProducesResponseType(typeof(IEnumerable<ConvocadoDaBiopsicossocialDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid chamadaId,
        [FromCursor("convocados-da-avaliacao-biopsicossocial", "processoSeletivoId", "chamadaId", RequireUserBinding = true)] PageRequest page,
        [FromBody] ConsultarConvocadosDaBiopsicossocialRequest request, [FromQuery(Name = "include_total")] bool incluirTotal,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(request);
        Result<PaginaDeConvocadosDaBiopsicossocial> lista = await queryBus.Send(new ListarConvocadosDaBiopsicossocialQuery(
            ExigeConsultaDosConvocadosDaBiopsicossocialAttribute.ChamadaAutorizada(HttpContext), request.ComoFiltros(),
            new(page.AfterId, page.AfterSortKey, page.Limit, page.Direction), incluirTotal), cancellationToken).ConfigureAwait(false);
        return lista.IsFailure
            ? lista.ToActionResult(mapper)
            : await this.OkPaginatedAsync(lista.Value!.Itens, lista.Value.Anterior, lista.Value.Proximo, page, lista.Value.Total,
                cancellationToken).ConfigureAwait(false);
    }
}
