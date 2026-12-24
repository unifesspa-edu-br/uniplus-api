namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Consulta da agenda de sessões de uma banca de etapa, para a unidade que a organiza e para quem está designado à banca.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/etapas/{etapaId:guid}/bancas/{bancaId:guid}")]
public sealed class AgendaDasBancasController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Resume as chamadas que encaminharam convocações à banca, com a forma da sessão e o primeiro dia permitido de cada uma.</summary>
    [HttpGet("resumo-das-sessoes")]
    [EndpointName("ObterResumoDasSessoesDaBanca")]
    [ExigeAgendaDasBancas(PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.SessoesDaBancaConsultar)]
    [VendorMediaType(Resource = "resumo-das-sessoes-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(ResumoDasSessoesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Resumir(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        Ok(await queryBus.Send(new ObterResumoDasSessoesQuery(processoSeletivoId, AcessoAAgendaNaRequisicao.Acesso(HttpContext).Ato), cancellationToken)
            .ConfigureAwait(false));

    /// <summary>
    /// Lista as sessões da banca, por início, para quem está designado à banca ou agenda pela unidade e indica a banca das pessoas convocadas.
    /// O que se pode fazer com cada uma só vem para quem pode agendar.
    /// </summary>
    [HttpGet("sessoes")]
    [EndpointName("ListarSessoesDaBanca")]
    [ExigeAgendaDasBancas(PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.SessoesDaBancaConsultar)]
    [VendorMediaType(Resource = "sessao-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<SessaoAgendadaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId,
        [FromCursor("sessoes-da-banca", "processoSeletivoId", "faseId", "etapaId", "bancaId", RequireUserBinding = true)] PageRequest page,
        [FromQuery(Name = "chamadaId")] Guid? chamadaId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        PaginaDaAgenda<SessaoAgendadaDto> pagina = await queryBus.Send(new ListarSessoesDaBancaQuery(
            processoSeletivoId, AcessoAAgendaNaRequisicao.Acesso(HttpContext), chamadaId, Pedida(page)), cancellationToken).ConfigureAwait(false);
        return await this.OkPaginatedAsync(pagina.Itens, pagina.Anterior, pagina.Proximo, page, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Lista as convocações encaminhadas à banca que ainda não têm sessão, por número da inscrição; só para quem pode agendar e,
    /// além disso, está designado à banca ou indica a banca das pessoas convocadas.</summary>
    [HttpGet("convocacoes-sem-sessao")]
    [EndpointName("ListarConvocacoesSemSessaoDaBanca")]
    [ExigeAgendaDasBancas(PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar)]
    [VendorMediaType(Resource = "convocacao-sem-sessao-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<ConvocacaoSemSessaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListarSemSessao(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId,
        [FromCursor("convocacoes-sem-sessao-da-banca", "processoSeletivoId", "faseId", "etapaId", "bancaId", RequireUserBinding = true)] PageRequest page,
        [FromQuery(Name = "chamadaId")] Guid? chamadaId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        PaginaDaAgenda<ConvocacaoSemSessaoDto> pagina = await queryBus.Send(new ListarConvocacoesSemSessaoQuery(
            processoSeletivoId, AcessoAAgendaNaRequisicao.Acesso(HttpContext), chamadaId, Pedida(page)), cancellationToken).ConfigureAwait(false);
        return await this.OkPaginatedAsync(pagina.Itens, pagina.Anterior, pagina.Proximo, page, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Abre os links das salas de uma sessão; só para quem está designado à banca.</summary>
    [HttpGet("sessoes/{sessaoId:guid}/links")]
    [EndpointName("ObterLinksDaSessaoDaBanca")]
    [ExigeAgendaDasBancas(PermissaoSelecao.SessoesDaBancaConsultar)]
    [VendorMediaType(Resource = "links-da-sessao-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(LinksDaSessaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> AbrirLinks(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, Guid sessaoId, CancellationToken cancellationToken)
    {
        Result<LinksDaSessaoDto> links = await queryBus.Send(
            new ObterLinksDaSessaoQuery(AcessoAAgendaNaRequisicao.Acesso(HttpContext), sessaoId), cancellationToken).ConfigureAwait(false);
        return links.IsSuccess ? Ok(links.Value) : links.ToActionResult(mapper);
    }

    private static PaginaPedida Pedida(PageRequest page) => new(page.AfterSortKey, page.AfterId, page.Limit, page.Direction, IncluirTotal: false);
}
