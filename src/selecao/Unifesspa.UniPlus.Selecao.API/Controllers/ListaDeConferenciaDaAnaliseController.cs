namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.ListaDeConferenciaDaAnalise;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A lista de conferência de cada análise, que a unidade escolhe no cadastro sem retificar o edital.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}")]
[ResponseCache(NoStore = true)]
public sealed class ListaDeConferenciaDaAnaliseController(ICommandBus comandos, IDomainErrorMapper mapper) : ControllerBase
{
    private const string DescricaoDaRevisao = "A revisão da escolha depois da mudança, a enviar no If-Match da troca seguinte.";

    /// <summary>Escolhe ou troca a lista de conferência de uma análise da fase, a partir da revisão lida.</summary>
    /// <remarks>
    /// Os itens são copiados no momento da escolha: mudar ou desativar a lista no cadastro não muda o que foi escolhido. A revisão está em
    /// <c>etagDaListaDeConferencia</c>, na lista das análises com bancas, e é <c>"0"</c> na primeira escolha. Repetir a mesma lista, com os
    /// mesmos itens, não cria registro novo.
    /// </remarks>
    [HttpPut("bancas/{bancaDeclaradaId:guid}/lista-de-conferencia")]
    [EndpointName("EscolherListaDeConferenciaDaFase")]
    [VendorMediaType(Resource = "lista-de-conferencia-da-analise", Versions = [1])]
    [Consumes("application/json")]
    [PrecondicaoObrigatoria]
    [EmiteHeader("ETag", DescricaoDaRevisao, Status = "204")]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> EscolherNaFase(
        Guid processoSeletivoId, Guid faseId, Guid bancaDeclaradaId, EscolherListaDeConferenciaRequest pedido,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        EscolherAsync(new(processoSeletivoId, faseId, null, bancaDeclaradaId), pedido, ifMatch, cancellationToken);

    /// <summary>Escolhe ou troca a lista de conferência de uma análise da etapa, a partir da revisão lida.</summary>
    /// <remarks>As mesmas regras da análise da fase.</remarks>
    [HttpPut("etapas/{etapaId:guid}/bancas/{bancaDeclaradaId:guid}/lista-de-conferencia")]
    [EndpointName("EscolherListaDeConferenciaDaEtapa")]
    [VendorMediaType(Resource = "lista-de-conferencia-da-analise", Versions = [1])]
    [Consumes("application/json")]
    [PrecondicaoObrigatoria]
    [EmiteHeader("ETag", DescricaoDaRevisao, Status = "204")]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> EscolherNaEtapa(
        Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaDeclaradaId, EscolherListaDeConferenciaRequest pedido,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        EscolherAsync(new(processoSeletivoId, faseId, etapaId, bancaDeclaradaId), pedido, ifMatch, cancellationToken);

    private async Task<IActionResult> EscolherAsync(
        LugarDaAnalise lugar, EscolherListaDeConferenciaRequest pedido, string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<PrecondicaoIfMatch> precondicao = IfMatchHeader.Analisar(ifMatch);
        return precondicao.IsFailure
            ? precondicao.ToActionResult(mapper)
            : Resposta(await comandos
                .Send(new EscolherListaDeConferenciaCommand(lugar, pedido.ListaDeConferenciaId, precondicao.Value!), cancellationToken)
                .ConfigureAwait(false));
    }

    private IActionResult Resposta(Result<RevisaoDoRegistro> escolhida)
    {
        if (escolhida.IsFailure)
        {
            return escolhida.ToActionResult(mapper);
        }

        Response.Headers.ETag = escolhida.Value!.ETag;
        return NoContent();
    }
}
