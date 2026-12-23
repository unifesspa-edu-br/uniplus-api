namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Erros que a banca aponta no cálculo da classificação.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/bancas/{bancaId:guid}")]
public sealed class ApontamentosDaClassificacaoController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    // Abaixo dos 30 KiB a partir dos quais o corpo guardado para a chave de idempotência vai para um arquivo temporário: o texto do
    // erro não pode ir a disco em claro.
    private const int LimiteDoCorpoEmBytes = 16 * 1024;

    /// <summary>Registra um erro que a banca viu num cálculo da classificação, no cálculo inteiro ou numa inscrição num curso.</summary>
    [HttpPost("apontamentos-da-classificacao")]
    [EndpointName("ApontarErroNaClassificacao")]
    [ExigeAtoDaBancaDaClassificacao]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequestSizeLimit(LimiteDoCorpoEmBytes)]
    [VendorMediaType(Resource = "apontamento-da-classificacao", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDoApontamentoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge,
        Description = "O corpo passa de 16 KiB (uniplus.requisicao.corpo_acima_do_limite).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Apontar(Guid processoSeletivoId, Guid faseId, Guid bancaId,
        [FromBody] ApontarErroNaClassificacaoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ApontarErroNaClassificacaoCommand comando = new(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), request.CalculoId,
            new PedidoDeApontamento(request.InscricaoId, request.OfertaCursoOrigemId, request.TextoDoErro));
        Result<ReciboDoApontamentoDto> resultado = await commandBus.Send(comando, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(mapper);
        }
        Response.Headers.CacheControl = "no-store";
        return Ok(resultado.Value);
    }
}
