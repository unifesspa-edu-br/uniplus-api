namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.RecursosAcessibilidade;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.RecursosAcessibilidade;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Endpoints públicos de leitura (<c>GET /api/configuracao/recursos-acessibilidade</c>,
/// <c>GET /api/configuracao/recursos-acessibilidade/{id}</c>) e endpoints admin
/// (<c>POST/PUT/DELETE /api/configuracao/admin/recursos-acessibilidade</c>) restritos à
/// permissão de manutenção (UNI-REQ-0012).
/// </summary>
[ApiController]
[Authorize]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "ASP.NET Core ControllerFeatureProvider só descobre controllers public.")]
public sealed class RecursosAcessibilidadeController : ControllerBase
{
    private const string ResourceTag = "recursos-acessibilidade";

    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;
    private readonly IResourceLinksBuilder<RecursoAcessibilidadeDto> _linksBuilder;

    public RecursosAcessibilidadeController(
        ICommandBus commandBus,
        IQueryBus queryBus,
        IDomainErrorMapper mapper,
        IResourceLinksBuilder<RecursoAcessibilidadeDto> linksBuilder)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
        _linksBuilder = linksBuilder;
    }

    /// <summary>
    /// Lista os recursos de acessibilidade ativos, paginados por cursor opaco
    /// bidirecional (ADR-0026 + ADR-0089). Navegação via header <c>Link</c>; cada
    /// item carrega seu <c>_links.self</c> (ADR-0029).
    /// </summary>
    [HttpGet("recursos-acessibilidade")]
    [EndpointName("ListarRecursosDeAcessibilidade")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "recurso-acessibilidade", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<RecursoAcessibilidadeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(
        [FromCursor(ResourceTag)] PageRequest page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        ListarRecursosAcessibilidadeResult resultado = await _queryBus
            .Send(new ListarRecursosAcessibilidadeQuery(page.AfterSortKey, page.AfterId, page.Limit, page.Direction), cancellationToken)
            .ConfigureAwait(false);

        RecursoAcessibilidadeDto[] comLinks =
            [.. resultado.Items.Select(r => r with { Links = _linksBuilder.Build(r) })];

        return await this.OkPaginatedAsync(
            comLinks, resultado.Anterior, resultado.Proximo, page,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Obtém um recurso de acessibilidade pelo Id. Responde 404 com o código do cadastro não encontrado quando inexistente.</summary>
    [HttpGet("recursos-acessibilidade/{id:guid}")]
    [EndpointName("ObterRecursoDeAcessibilidade")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "recurso-acessibilidade", Versions = [1])]
    [ProducesResponseType(typeof(RecursoAcessibilidadeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken cancellationToken)
    {
        Result<RecursoAcessibilidadeDto> resultado = await _queryBus
            .Send(new ObterRecursoAcessibilidadePorIdQuery(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value! with { Links = _linksBuilder.Build(resultado.Value!) })
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>Cria um novo recurso de acessibilidade. Exige a permissão de manutenção. Idempotency-Key obrigatório (ADR-0027).</summary>
    [HttpPost("admin/recursos-acessibilidade")]
    [EndpointName("CadastrarRecursoDeAcessibilidade")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.RecursosAcessibilidadeManter, ResourceTipo = ResourceTiposConfiguracao.RecursoAcessibilidade)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Criar(
        [FromBody] CriarRecursoAcessibilidadeCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<Guid> resultado = await _commandBus
            .Send(command, cancellationToken)
            .ConfigureAwait(false);

        return resultado.ToCreatedResult(this, nameof(ObterPorId), _mapper);
    }

    /// <summary>Atualiza um recurso de acessibilidade existente. Exige a permissão de manutenção.</summary>
    [HttpPut("admin/recursos-acessibilidade/{id:guid}")]
    [EndpointName("AlterarRecursoDeAcessibilidade")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.RecursosAcessibilidadeManter, ResourceTipo = ResourceTiposConfiguracao.RecursoAcessibilidade)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Atualizar(
        Guid id,
        [FromBody] AtualizarRecursoAcessibilidadeCommand command,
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

    /// <summary>Remove um recurso de acessibilidade quando não é citado por processo seletivo. Exige a permissão de manutenção.</summary>
    [HttpDelete("admin/recursos-acessibilidade/{id:guid}")]
    [EndpointName("ExcluirRecursoDeAcessibilidade")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.RecursosAcessibilidadeManter, ResourceTipo = ResourceTiposConfiguracao.RecursoAcessibilidade)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remover(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new RemoverRecursoAcessibilidadeCommand(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }
}
