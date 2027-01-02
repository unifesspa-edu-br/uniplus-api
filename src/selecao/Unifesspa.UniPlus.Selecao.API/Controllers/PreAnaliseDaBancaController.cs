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

/// <summary>A conclusão da pré-análise, que entrega à pessoa os pedidos de reenvio e o parecer preliminar.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/etapas/{etapaId:guid}/bancas/{bancaId:guid}/avaliacoes/{avaliacaoId:guid}/conclusoes")]
public sealed class PreAnaliseDaBancaController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Conclui a pré-análise com a conferência inteira. O pedido sobre formulário com o prazo encerrado não é entregue e
    /// volta na resposta.
    /// </summary>
    [HttpPost]
    [EndpointName("ConcluirPreAnaliseDaBanca")]
    [ExigeAtoDaBancaEmQueSeAssumeCadastro(PermissaoSelecao.AvaliacoesAvaliar)]
    [ExigeOIfMatchDaAvaliacao]
    [PrecondicaoObrigatoria]
    [RequiresIdempotencyKey]
    [EmiteETag(Descricao = "Versão nova do cadastro, depois da conclusão.")]
    [VendorMediaType(Resource = "conclusao-da-pre-analise", Versions = [1])]
    [ProducesResponseType(typeof(PreAnaliseConcluidaDto), StatusCodes.Status201Created)]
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
    public async Task<IActionResult> Concluir([FromRoute] RotaDoCadastroDaBanca rota, [FromBody] ConcluirPreAnaliseRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        ArgumentNullException.ThrowIfNull(request);
        // O filtro já recusou o If-Match ausente ou malformado; aqui só se lê o valor que ele aceitou.
        PrecondicaoIfMatch precondicao = PrecondicaoDaAvaliacao.Exigir(ifMatch).Value!;
        Result<PreAnaliseConcluidaDto> concluida = await commandBus.Send(new ConcluirPreAnaliseCommand(rota.ProcessoSeletivoId,
            AtoDaBancaNaRequisicao.Ato(HttpContext), rota.AvaliacaoId, precondicao, request.VersaoDasMarcacoes, request.ParaConclusao()),
            cancellationToken).ConfigureAwait(false);
        return concluida.IsFailure ? concluida.ToActionResult(mapper) : Criada(concluida.Value!);
    }

    private ObjectResult Criada(PreAnaliseConcluidaDto concluida)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.ETag = concluida.ETag;
        return StatusCode(StatusCodes.Status201Created, concluida);
    }
}
