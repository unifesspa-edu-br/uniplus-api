namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.Application.Commands.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;

/// <summary>A indicação, pela unidade, da banca de cada pessoa convocada, quando o sistema não a escolhe.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}")]
public sealed class IndicacaoDaBancaController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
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
