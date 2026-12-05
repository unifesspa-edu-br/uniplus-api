namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TermosConsentimento;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.TermosConsentimento;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Endpoints públicos de leitura (<c>GET /api/configuracao/termos-consentimento</c>,
/// <c>GET /api/configuracao/termos-consentimento/{id}</c>) e endpoints admin
/// (<c>POST/PUT/DELETE /api/configuracao/admin/termos-consentimento</c>, revisar e
/// promover) restritos à permissão de manutenção (UNI-REQ-0086, catálogo — issue #1018).
/// </summary>
[ApiController]
[Authorize]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "ASP.NET Core ControllerFeatureProvider só descobre controllers public.")]
public sealed class TermosConsentimentoController : ControllerBase
{
    private const string ResourceTag = "termos-consentimento";

    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;
    private readonly IResourceLinksBuilder<TermoConsentimentoResumoDto> _resumoLinksBuilder;
    private readonly IResourceLinksBuilder<TermoConsentimentoDto> _linksBuilder;

    public TermosConsentimentoController(
        ICommandBus commandBus,
        IQueryBus queryBus,
        IDomainErrorMapper mapper,
        IResourceLinksBuilder<TermoConsentimentoResumoDto> resumoLinksBuilder,
        IResourceLinksBuilder<TermoConsentimentoDto> linksBuilder)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
        _resumoLinksBuilder = resumoLinksBuilder;
        _linksBuilder = linksBuilder;
    }

    /// <summary>
    /// Lista os termos de consentimento vivos, paginados por cursor opaco
    /// bidirecional (ADR-0026 + ADR-0089). Não inclui as versões promovidas —
    /// use <see cref="ObterPorId"/> para o termo completo. Aceita filtro
    /// opcional de busca por nome (issue #1105); o cliente reanexa o filtro a
    /// cada página ao seguir o <c>cursor</c> do header <c>Link</c> — que já o
    /// preserva automaticamente.
    /// </summary>
    /// <param name="page">Cursor decodificado (<c>cursor</c>/<c>limit</c>/<c>direction</c> da requisição).</param>
    /// <param name="q">
    /// Termo de busca livre (caixa-insensível) sobre o <c>Nome</c> do termo;
    /// ausente/vazio = sem filtro. O cursor só continua com a mesma busca (ADR-0026):
    /// outro <c>q</c> é recusado com 400 (<c>uniplus.paginacao.cursor_invalido</c>),
    /// então mantenha <c>q</c> fixo ao seguir prev/next.
    /// </param>
    /// <param name="cancellationToken">Token de cancelamento da requisição.</param>
    [HttpGet("termos-consentimento")]
    [EndpointName("ListarTermosDeConsentimento")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "termo-consentimento", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<TermoConsentimentoResumoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity, Description = "Texto pesquisado com mais de 200 caracteres, sem contar os espaços das pontas (uniplus.consulta.busca_muito_longa), ou outro parâmetro de consulta inválido.")]
    public async Task<IActionResult> Listar(
        [FromCursor(ResourceTag)] PageRequest page,
        [FromQuery(Name = BuscaPedida.NomeDoParametro)] [Description(
            "Termo de busca livre (caixa-insensível) sobre o Nome do termo de consentimento; " +
            "ausente/vazio = sem filtro. Até 200 caracteres, sem contar os espaços das pontas. O cursor só continua com a mesma busca: outro termo é recusado com 400. Mantenha fixo ao navegar prev/next.")]
        string? q,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        string? searchTerm = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
        Result<string?> busca = BuscaPedida.Validar(searchTerm);
        if (!busca.IsSuccess)
        {
            return busca.ToActionResult(_mapper);
        }

        ListarTermosConsentimentoResult resultado = await _queryBus
            .Send(new ListarTermosConsentimentoQuery(page.AfterSortKey, page.AfterId, page.Limit, page.Direction, searchTerm), cancellationToken)
            .ConfigureAwait(false);

        return await MontarPaginaAsync(resultado, page, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IActionResult> MontarPaginaAsync(
        ListarTermosConsentimentoResult resultado, PageRequest page, CancellationToken cancellationToken)
    {
        TermoConsentimentoResumoDto[] comLinks =
            [.. resultado.Items.Select(t => t with { Links = _resumoLinksBuilder.Build(t) })];

        return await this.OkPaginatedAsync(
            comLinks, resultado.Anterior, resultado.Proximo, page,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Obtém um termo pelo Id, com a lista completa de versões promovidas. Responde 404 com o código do cadastro não encontrado quando inexistente.</summary>
    [HttpGet("termos-consentimento/{id:guid}")]
    [EndpointName("ObterTermoDeConsentimento")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "termo-consentimento", Versions = [1])]
    [ProducesResponseType(typeof(TermoConsentimentoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken cancellationToken)
    {
        Result<TermoConsentimentoDto> resultado = await _queryBus
            .Send(new ObterTermoConsentimentoPorIdQuery(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value! with { Links = _linksBuilder.Build(resultado.Value!) })
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>Cria um novo termo (rascunho vazio ou com campos iniciais). Exige a permissão de manutenção. Idempotency-Key obrigatório (ADR-0027).</summary>
    [HttpPost("admin/termos-consentimento")]
    [EndpointName("CadastrarTermoDeConsentimento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.TermosConsentimentoManter, ResourceTipo = ResourceTiposConfiguracao.TermoConsentimento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Criar(
        [FromBody] CriarTermoConsentimentoCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<Guid> resultado = await _commandBus
            .Send(command, cancellationToken)
            .ConfigureAwait(false);

        return resultado.ToCreatedResult(this, nameof(ObterPorId), _mapper);
    }

    /// <summary>
    /// Edita o rascunho corrente (texto, base legal, forma de aceite). Se o
    /// rascunho já estava revisado, a edição reverte o status para
    /// <c>EM_ELABORACAO</c> e limpa a marca de revisão. Exige a permissão de manutenção.
    /// </summary>
    [HttpPut("admin/termos-consentimento/{id:guid}/rascunho")]
    [EndpointName("AlterarRascunhoDoTermoDeConsentimento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.TermosConsentimentoManter, ResourceTipo = ResourceTiposConfiguracao.TermoConsentimento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> EditarRascunho(
        Guid id,
        [FromBody] EditarRascunhoTermoConsentimentoCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (this.ConferirIdDaRota(id, command.Id, _mapper) is { } divergente)
        {
            return divergente;
        }

        Result resultado = await _commandBus
            .Send(command, cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Marca o rascunho corrente como revisado — operação distinta da edição
    /// comum, grava o ator explícito da chamada. Exige a permissão de manutenção.
    /// </summary>
    [HttpPost("admin/termos-consentimento/{id:guid}/revisar")]
    [EndpointName("MarcarRascunhoDoTermoDeConsentimentoComoRevisado")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.TermosConsentimentoManter, ResourceTipo = ResourceTiposConfiguracao.TermoConsentimento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> MarcarRevisado(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new MarcarRevisadoTermoConsentimentoCommand(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Promove o rascunho revisado a uma nova versão imutável. Exige a permissão de
    /// manutenção.
    /// </summary>
    [HttpPost("admin/termos-consentimento/{id:guid}/promover")]
    [EndpointName("GerarVersaoDoTermoDeConsentimento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.TermosConsentimentoManter, ResourceTipo = ResourceTiposConfiguracao.TermoConsentimento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Promover(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new PromoverVersaoTermoConsentimentoCommand(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>Remove um termo sem versão promovida quando não é exigido por processo seletivo. Exige a permissão de manutenção.</summary>
    [HttpDelete("admin/termos-consentimento/{id:guid}")]
    [EndpointName("ExcluirTermoDeConsentimento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.TermosConsentimentoManter, ResourceTipo = ResourceTiposConfiguracao.TermoConsentimento)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remover(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new RemoverTermoConsentimentoCommand(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }
}
