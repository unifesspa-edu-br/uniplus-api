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

/// <summary>A devolução de um cadastro decidido para nova análise, por quem conduz a banca.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/etapas/{etapaId:guid}/bancas/{bancaId:guid}/avaliacoes/{avaliacaoId:guid}/devolucoes")]
public sealed class DevolucoesDaBancaController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Devolve para nova análise um cadastro com parecer ou, na banca que vota, com a votação encerrada.</summary>
    /// <remarks>
    /// Exige o <c>If-Match</c> com o <c>ETag</c> do cadastro aberto: se o cadastro ou os documentos mudaram depois, a devolução é
    /// recusada. O parecer, quando há, deixa de ser o vigente e continua gravado, e o cadastro volta a estar em análise: na banca
    /// de ato individual, com a mesma pessoa; na que decide por votação, em nova votação, e os votos anteriores ficam só no
    /// histórico.
    /// </remarks>
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost]
    [EndpointName("DevolverCadastroDaBanca")]
    [ExigeAtoDaBancaQueAnalisaCadastros(PermissaoSelecao.AvaliacoesConduzir)]
    [ExigeOIfMatchDaAvaliacao]
    [PrecondicaoObrigatoria]
    [RequiresIdempotencyKey]
    [EmiteETag(Descricao = "Versão nova do cadastro, depois da devolução.")]
    [VendorMediaType(Resource = "devolucao-da-avaliacao", Versions = [1])]
    [ProducesResponseType(typeof(CadastroDevolvidoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Devolver([FromRoute] RotaDoCadastroDaBanca rota, [FromBody] DevolverCadastroRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        ArgumentNullException.ThrowIfNull(request);
        // O filtro já recusou o If-Match ausente ou malformado; aqui só se lê o valor que ele aceitou.
        PrecondicaoIfMatch precondicao = PrecondicaoDaAvaliacao.Exigir(ifMatch).Value!;
        Result<CadastroDevolvidoDto> devolvido = await commandBus.Send(new DevolverCadastroCommand(rota.ProcessoSeletivoId,
            AtoDaBancaNaRequisicao.Ato(HttpContext), rota.AvaliacaoId, precondicao, request.Justificativa),
            cancellationToken).ConfigureAwait(false);
        return devolvido.IsFailure ? devolvido.ToActionResult(mapper) : Criado(devolvido.Value!);
    }

    private ObjectResult Criado(CadastroDevolvidoDto devolvido)
    {
        Response.Headers.ETag = devolvido.ETag;
        return StatusCode(StatusCodes.Status201Created, devolvido);
    }
}
