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
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>Atribuição dos cadastros de uma banca de etapa por quem a conduz.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/etapas/{etapaId:guid}/bancas/{bancaId:guid}/atribuicoes")]
public sealed class AtribuicoesDaBancaController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Passa à pessoa escolhida cadastros da banca, livres ou de outra pessoa, todos ou nenhum.</summary>
    [HttpPost]
    [EndpointName("AtribuirCadastrosDaBanca")]
    [ExigeAtoDaBancaEmQueSeAssumeCadastro(PermissaoSelecao.AvaliacoesConduzir)]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "cadastros-atribuidos", Versions = [1])]
    [ProducesResponseType(typeof(CadastrosAtribuidosDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Atribuir(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId,
        [FromBody] AtribuirCadastrosRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<CadastrosAtribuidosDto> resultado = await commandBus.Send(new AtribuirCadastrosCommand(processoSeletivoId,
            AtoDaBancaNaRequisicao.Ato(HttpContext), request.AvaliacaoIds, request.DesignacaoId, request.Justificativa), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(mapper);
        }
        Response.Headers.CacheControl = "no-store";
        return StatusCode(StatusCodes.Status201Created, resultado.Value);
    }
}
