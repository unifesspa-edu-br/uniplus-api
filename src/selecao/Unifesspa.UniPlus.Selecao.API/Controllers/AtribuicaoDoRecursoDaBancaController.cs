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
using Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>Com quem está o recurso onde uma só pessoa decide: a pessoa assume, ou quem conduz a banca atribui.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/bancas/{bancaId:guid}/julgamentos-de-recurso/{julgamentoId:guid}")]
public sealed class AtribuicaoDoRecursoDaBancaController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Passa a quem faz o pedido o recurso que ainda não está com ninguém. Só onde uma só pessoa decide e o edital deixa o
    /// avaliador escolher.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="julgamentoId">O julgamento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpPost("assuncao")]
    [EndpointName("AssumirRecursoDoJulgamento")]
    [ExigeAtoDaBancaDeRecurso(PermissaoSelecao.RecursosJulgar)]
    [RequiresIdempotencyKey]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recibo-da-assuncao-do-recurso", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDaAssuncaoDoRecursoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Assumir(
        Guid processoSeletivoId, Guid faseId, Guid bancaId, Guid julgamentoId, CancellationToken cancellationToken)
    {
        Result<ReciboDaAssuncaoDoRecursoDto> resultado = await commandBus.Send(
            new AssumirRecursoDoJulgamentoCommand(new(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), julgamentoId)),
            cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? NoJulgamento(new { processoSeletivoId, faseId, bancaId, julgamentoId }, resultado.Value!)
            : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Passa o recurso, livre ou de outra pessoa, a quem está designado em exercício na banca, ou a quem faz o pedido. Cabe a
    /// quem conduz o julgamento, na presidência ou na vice, onde uma só pessoa decide.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="julgamentoId">O julgamento.</param>
    /// <param name="request">A pessoa escolhida, a atribuição que a consulta mostrava e a justificativa.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpPost("atribuicoes")]
    [EndpointName("AtribuirRecursoDoJulgamento")]
    [ExigeAtoDaBancaDeRecurso(PermissaoSelecao.RecursosPresidirJulgamento)]
    [RequiresIdempotencyKey]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recibo-da-atribuicao-do-recurso", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDaAtribuicaoDoRecursoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Atribuir(Guid processoSeletivoId, Guid faseId, Guid bancaId, Guid julgamentoId,
        [FromBody] AtribuirRecursoDoJulgamentoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<ReciboDaAtribuicaoDoRecursoDto> resultado = await commandBus.Send(
            new AtribuirRecursoDoJulgamentoCommand(new(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), julgamentoId),
                request.DesignacaoId, request.AtribuicaoVistaId, request.Justificativa),
            cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? NoJulgamento(new { processoSeletivoId, faseId, bancaId, julgamentoId }, resultado.Value!)
            : resultado.ToActionResult(mapper);
    }

    // O recibo aponta para o julgamento, que mostra com quem o recurso ficou.
    private CreatedAtActionResult NoJulgamento(object rota, object recibo) =>
        CreatedAtAction(nameof(JulgamentosDeRecursoDaBancaController.Obter), "JulgamentosDeRecursoDaBanca", rota, recibo);
}
