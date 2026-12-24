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

/// <summary>O parecer de quem está com o cadastro sobre os documentos dele.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/etapas/{etapaId:guid}/bancas/{bancaId:guid}/avaliacoes/{avaliacaoId:guid}/pareceres")]
public sealed class PareceresDaBancaController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Registra o parecer sobre o cadastro inteiro, com a decisão de cada documento.</summary>
    /// <remarks>
    /// Exige o <c>If-Match</c> com o <c>ETag</c> do cadastro aberto: se o cadastro ou os documentos mudaram depois, o parecer é
    /// recusado. O cadastro passa a concluído, e só volta a ser analisado se for devolvido.
    /// </remarks>
    [HttpPost]
    [EndpointName("RegistrarParecerDaBanca")]
    [ExigeAtoDaBancaDaEtapa(PermissaoSelecao.AvaliacoesAvaliar)]
    [ExigeOIfMatchDaAvaliacao]
    [PrecondicaoObrigatoria]
    [RequiresIdempotencyKey]
    [EmiteETag(Descricao = "Versão nova do cadastro, depois do parecer.")]
    [VendorMediaType(Resource = "parecer-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(ParecerRegistradoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Registrar([FromRoute] RotaDoCadastroDaBanca rota, [FromBody] RegistrarParecerDaBancaRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        ArgumentNullException.ThrowIfNull(request);
        // O filtro já recusou o If-Match ausente ou malformado; aqui só se lê o valor que ele aceitou.
        PrecondicaoIfMatch precondicao = PrecondicaoDaAvaliacao.Exigir(ifMatch).Value!;
        Result<ParecerRegistradoDto> registrado = await commandBus.Send(new RegistrarParecerDaBancaCommand(rota.ProcessoSeletivoId,
            AtoDaBancaNaRequisicao.Ato(HttpContext), rota.AvaliacaoId, precondicao, request.VersaoDasMarcacoes, request.ParaParecer()),
            cancellationToken).ConfigureAwait(false);
        return registrado.IsFailure ? registrado.ToActionResult(mapper) : Criado(registrado.Value!);
    }

    private ObjectResult Criado(ParecerRegistradoDto registrado)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.ETag = registrado.ETag;
        return StatusCode(StatusCodes.Status201Created, registrado);
    }
}
