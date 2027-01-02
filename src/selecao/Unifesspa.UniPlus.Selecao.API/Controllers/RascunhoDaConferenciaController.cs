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
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A gravação parcial das marcações da lista de conferência por quem está com o cadastro.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/etapas/{etapaId:guid}/bancas/{bancaId:guid}/avaliacoes/{avaliacaoId:guid}/rascunho-da-conferencia")]
public sealed class RascunhoDaConferenciaController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Salva parte das marcações da lista de conferência, sem registrar parecer nem concluir nada.</summary>
    /// <remarks>
    /// Exige o <c>If-Match</c> com o <c>ETag</c> do cadastro aberto. Envie só os itens alterados, com a versão das marcações salvas que
    /// se leu; repetir o que já está salvo é aceito mesmo com versão antiga.
    /// </remarks>
    [HttpPatch]
    [EndpointName("GravarRascunhoDaConferencia")]
    [ExigeAtoDaBancaEmQueSeAssumeCadastro(PermissaoSelecao.AvaliacoesAvaliar)]
    [ExigeOIfMatchDaAvaliacao]
    [PrecondicaoObrigatoria]
    [VendorMediaType(Resource = "rascunho-da-conferencia", Versions = [1])]
    [ProducesResponseType(typeof(RascunhoGravadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Gravar([FromRoute] RotaDoCadastroDaBanca rota, [FromBody] GravarRascunhoDaConferenciaRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        ArgumentNullException.ThrowIfNull(request);
        // O filtro já recusou o If-Match ausente ou malformado; aqui só se lê o valor que ele aceitou.
        PrecondicaoIfMatch precondicao = PrecondicaoDaAvaliacao.Exigir(ifMatch).Value!;
        Result<RascunhoGravadoDto> gravadas = await commandBus.Send(new GravarRascunhoDaConferenciaCommand(rota.ProcessoSeletivoId,
            AtoDaBancaNaRequisicao.Ato(HttpContext), rota.AvaliacaoId, precondicao, request.VersaoDasMarcacoes, request.ParaMarcacoes(),
            request.ParaAPreAnalise()), cancellationToken).ConfigureAwait(false);
        if (gravadas.IsFailure)
        {
            return gravadas.ToActionResult(mapper);
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(gravadas.Value);
    }
}
