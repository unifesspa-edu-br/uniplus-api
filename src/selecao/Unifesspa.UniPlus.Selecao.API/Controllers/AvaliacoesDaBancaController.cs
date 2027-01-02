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
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>Cadastros que uma banca de etapa recebeu para avaliar.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/etapas/{etapaId:guid}/bancas/{bancaId:guid}/avaliacoes")]
public sealed class AvaliacoesDaBancaController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Passa a quem faz o pedido um cadastro da banca que ainda não tem pessoa avaliadora.</summary>
    [HttpPost("{avaliacaoId:guid}/assuncao")]
    [EndpointName("AssumirCadastroDaBanca")]
    [ExigeAtoDaBancaEmQueSeAssumeCadastro(PermissaoSelecao.AvaliacoesAvaliar)]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "cadastro-assumido", Versions = [1])]
    [ProducesResponseType(typeof(CadastroAssumidoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Assumir(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, Guid avaliacaoId,
        CancellationToken cancellationToken)
    {
        Result<CadastroAssumidoDto> resultado = await commandBus.Send(
            new AssumirCadastroCommand(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), avaliacaoId), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(mapper);
        }
        Response.Headers.CacheControl = "no-store";
        return StatusCode(StatusCodes.Status201Created, resultado.Value);
    }
}
