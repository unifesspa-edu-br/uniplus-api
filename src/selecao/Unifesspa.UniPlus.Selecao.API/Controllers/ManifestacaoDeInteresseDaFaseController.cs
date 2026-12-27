namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

/// <summary>A declaração de manifestação de interesse para a equipe da fase.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/manifestacao-de-interesse")]
public sealed class ManifestacaoDeInteresseDaFaseController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Consulta o que a versão publicada vigente declara sobre a manifestação de interesse.</summary>
    [HttpGet]
    [EndpointName("ObterManifestacaoDeInteresseDaFase")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ExigePermissaoNaFase(PermissaoSelecao.ManifestacoesDeInteresseConsultar, ouPermissao: PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo, RecusaComoProcesso = true)]
    [VendorMediaType(Resource = "manifestacao-de-interesse-da-fase", Versions = [1])]
    [ProducesResponseType(typeof(ManifestacaoDeInteresseDaFaseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Obter(Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken)
    {
        Result<ManifestacaoDeInteresseDaFaseDto> resultado = await queryBus.Send(
            new ObterManifestacaoDeInteresseDaFaseQuery(processoSeletivoId, faseId), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }
}
