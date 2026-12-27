namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

/// <summary>
/// A manifestação de interesse nas vagas remanescentes, do lado do candidato (UNI-REQ-0503). As rotas não recebem o id da
/// inscrição: o CPF e a conta do token resolvem a inscrição enviada. O rascunho e a inscrição cancelada respondem o mesmo 404
/// de quem não tem inscrição.
/// </summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{id:guid}/inscricao/manifestacao-de-interesse")]
public sealed class ManifestacaoDeInteresseDoCandidatoController(IQueryBus queryBus, ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Consulta a manifestação de interesse: o curso e cada chamada com prazo, em ordem crescente do número, com o início, o
    /// fim, a situação e, na chamada em que o candidato confirmou, o comprovante. A situação <c>CONFIRMADA</c> prevalece sobre
    /// as datas do prazo; sem confirmação, <c>JA_CONVOCADA</c> também prevalece: no processo que pede a confirmação uma só
    /// vez, quem já foi convocado não confirma. O processo sem nenhuma chamada com prazo responde 200, com a lista vazia e o
    /// motivo em <c>situacaoSemChamada</c>: a manifestação não é prevista ou o prazo ainda não foi definido.
    /// </summary>
    /// <param name="id">O processo seletivo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpGet]
    [EndpointName("ObterManifestacaoDeInteresseDoCandidato")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "manifestacao-de-interesse-do-candidato", Versions = [1])]
    [ProducesResponseType(typeof(ManifestacaoDeInteresseDoCandidatoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken)
    {
        Result<ManifestacaoDeInteresseDoCandidatoDto> resultado = await queryBus
            .Send(new ObterManifestacaoDoCandidatoQuery(id), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Confirma o interesse na chamada informada e devolve o comprovante. Repetir o pedido devolve o mesmo comprovante,
    /// inclusive depois do fim do prazo, e por isso a rota não recebe <c>Idempotency-Key</c>. O pedido nunca confirma outra
    /// chamada, mesmo com mais de um prazo aberto.
    /// </summary>
    /// <param name="id">O processo seletivo.</param>
    /// <param name="request">A chamada a confirmar.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpPost]
    [EndpointName("ManifestarInteresse")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "comprovante-da-manifestacao-de-interesse", Versions = [1])]
    [ProducesResponseType(typeof(ComprovanteDaManifestacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Confirmar(Guid id, [FromBody] ManifestarInteresseRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<ComprovanteDaManifestacaoDto> resultado = await commandBus
            .Send(new ManifestarInteresseCommand(id, request.NumeroDaChamada), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }
}
