namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Queries.Resultados;

/// <summary>O resultado da classificação para a própria pessoa candidata. A inscrição é a do dono do token.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{id:guid}/inscricao/resultados")]
public sealed class ResultadosDaInscricaoController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    private readonly IQueryBus _queryBus = queryBus;
    private readonly IDomainErrorMapper _mapper = mapper;

    /// <summary>
    /// Os resultados da classificação já publicados, do mais recente para o mais antigo, cada um com a situação da própria
    /// inscrição em cada curso escolhido. Antes da primeira publicação, e enquanto a inscrição não foi enviada, a lista vem vazia.
    /// </summary>
    [HttpGet]
    [EndpointName("ListarResultadosDaInscricao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "resultados-da-inscricao", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<ResultadoDaInscricaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(Guid id, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ResultadoDaInscricaoDto>> resultado = await _queryBus.Send(new ListarResultadosDaInscricaoQuery(id), cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }
}
