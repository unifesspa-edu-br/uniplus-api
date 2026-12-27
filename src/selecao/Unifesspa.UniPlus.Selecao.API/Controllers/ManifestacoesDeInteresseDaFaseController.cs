namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

/// <summary>
/// A manifestação de interesse na lista de espera, do lado da equipe que conduz a fase organizada em chamadas
/// (UNI-REQ-0503).
/// </summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/chamadas/{numero:int}")]
public sealed class ManifestacoesDeInteresseDaFaseController(IQueryBus queryBus, ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Define o prazo da manifestação de interesse da chamada, ou altera o que ela já tem. O corpo substitui o prazo inteiro.
    /// Antes de o prazo começar, as duas datas podem mudar; depois, o início não muda e o fim só pode ser adiado, o que
    /// reabre o prazo encerrado. Datas iguais às atuais respondem 204 sem gravar outro registro. As recusas das datas, da
    /// fase e da chamada vêm juntas.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase organizada em chamadas.</param>
    /// <param name="numero">O número da chamada, a partir de 1.</param>
    /// <param name="request">O início e o fim do prazo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpPut("prazo-da-manifestacao")]
    [EndpointName("DefinirPrazoDaManifestacao")]
    [ExigePermissaoNaFase(PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo, RecusaComoProcesso = true)]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirPrazo(Guid processoSeletivoId, Guid faseId, int numero,
        [FromBody] DefinirPrazoDaManifestacaoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result resultado = await commandBus.Send(
            new DefinirPrazoDaManifestacaoCommand(processoSeletivoId, faseId, numero, request.Inicio, request.Fim),
            cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Consulta o prazo atual da manifestação de interesse da chamada, para quem pode consultar as manifestações ou definir o
    /// prazo na unidade da fase. A chamada que ainda não tem prazo responde 404 com o código próprio, diferente do código do
    /// processo não encontrado.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase organizada em chamadas.</param>
    /// <param name="numero">O número da chamada, a partir de 1.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpGet("prazo-da-manifestacao")]
    [EndpointName("ObterPrazoDaManifestacao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ExigePermissaoNaFase(PermissaoSelecao.ManifestacoesDeInteresseConsultar, ouPermissao: PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo, RecusaComoProcesso = true)]
    [VendorMediaType(Resource = "prazo-da-manifestacao-de-interesse", Versions = [1])]
    [ProducesResponseType(typeof(PrazoDaManifestacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObterPrazo(Guid processoSeletivoId, Guid faseId, int numero, CancellationToken cancellationToken)
    {
        Result<PrazoDaManifestacaoDto> resultado = await queryBus.Send(
            new ObterPrazoDaManifestacaoQuery(processoSeletivoId, faseId, numero), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Lista as confirmações de interesse da chamada, da primeira à última que chegou. A linha não traz o nome nem o CPF: a
    /// unidade da fase cruza a lista com os convocados pelo número da inscrição. O curso sai pela permissão de dados
    /// públicos; o número da inscrição e a data e a hora, pela de dados internos, as duas na unidade da fase. O que a pessoa
    /// não pode ver é omitido, sem indicação. Cada inscrição exibida fica no registro de acessos.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase organizada em chamadas.</param>
    /// <param name="numero">O número da chamada, a partir de 1.</param>
    /// <param name="page">A página pedida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpGet("manifestacoes-de-interesse")]
    [EndpointName("ListarManifestacoesDaChamada")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ExigePermissaoNaFase(PermissaoSelecao.ManifestacoesDeInteresseConsultar, RecusaComoProcesso = true)]
    [VendorMediaType(Resource = "manifestacao-de-interesse-da-chamada", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<ManifestacaoDaChamadaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid faseId, int numero,
        [FromCursor("manifestacoes-de-interesse-da-chamada", "processoSeletivoId", "faseId", "numero")] PageRequest page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        Result<ManifestacoesDaChamada> resultado = await queryBus.Send(new ListarManifestacoesDaChamadaQuery(
            processoSeletivoId, faseId, numero, page.AfterSortKey, page.AfterId, page.Limit, page.Direction), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? await this.OkPaginatedAsync(resultado.Value!.Itens, resultado.Value.Anterior, resultado.Value.Proximo, page,
                cancellationToken: cancellationToken).ConfigureAwait(false)
            : resultado.ToActionResult(mapper);
    }

    /// <summary>Lista o vínculo ativo das pessoas que confirmaram interesse na chamada.</summary>
    [HttpGet("manifestacoes-de-interesse/vinculos")]
    [EndpointName("ListarVinculosDasManifestacoesDaChamada")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ExigePermissaoNaFase(PermissaoSelecao.ManifestacoesDeInteresseConsultar, RecusaComoProcesso = true)]
    [VendorMediaType(Resource = "vinculo-da-manifestacao-de-interesse", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<VinculoDaManifestacaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ListarVinculos(Guid processoSeletivoId, Guid faseId, int numero,
        [FromCursor("manifestacoes-de-interesse-da-chamada", "processoSeletivoId", "faseId", "numero")] PageRequest page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        Result<VinculosDasManifestacoesDaChamada> resultado = await queryBus.Send(new ListarVinculosDasManifestacoesDaChamadaQuery(
            processoSeletivoId, faseId, numero, page.AfterSortKey, page.AfterId, page.Limit, page.Direction), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? await this.OkPaginatedAsync(resultado.Value!.Itens, resultado.Value.Anterior, resultado.Value.Proximo, page,
                cancellationToken: cancellationToken).ConfigureAwait(false)
            : resultado.ToActionResult(mapper);
    }
}
