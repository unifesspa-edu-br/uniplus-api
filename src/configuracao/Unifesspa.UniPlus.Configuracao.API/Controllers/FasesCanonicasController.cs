namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.FasesCanonicas;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.FasesCanonicas;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Endpoints públicos de leitura (<c>GET /api/configuracao/fases-canonicas</c>,
/// <c>GET /api/configuracao/fases-canonicas/{id}</c>) e endpoints admin
/// (<c>POST/PUT/DELETE /api/configuracao/admin/fases-canonicas</c>) restritos à
/// permissão de manutenção (UNI-REQ-0064).
/// </summary>
[ApiController]
[Authorize]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "ASP.NET Core ControllerFeatureProvider só descobre controllers public.")]
public sealed class FasesCanonicasController : ControllerBase
{
    private const string ResourceTag = "fases-canonicas";

    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;
    private readonly IResourceLinksBuilder<FaseCanonicaDto> _linksBuilder;

    public FasesCanonicasController(
        ICommandBus commandBus,
        IQueryBus queryBus,
        IDomainErrorMapper mapper,
        IResourceLinksBuilder<FaseCanonicaDto> linksBuilder)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
        _linksBuilder = linksBuilder;
    }

    /// <summary>
    /// Lista as fases canônicas ativas, paginadas por cursor opaco bidirecional
    /// (ADR-0026 + ADR-0089). Navegação via header <c>Link</c>; cada item carrega
    /// seu <c>_links.self</c> (ADR-0029).
    /// </summary>
    [HttpGet("fases-canonicas")]
    [EndpointName("ListarTiposDeFase")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "fase-canonica", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<FaseCanonicaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(
        [FromCursor(ResourceTag)] PageRequest page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        ListarFasesCanonicasResult resultado = await _queryBus
            .Send(new ListarFasesCanonicasQuery(page.AfterSortKey, page.AfterId, page.Limit, page.Direction), cancellationToken)
            .ConfigureAwait(false);

        FaseCanonicaDto[] comLinks =
            [.. resultado.Items.Select(f => f with { Links = _linksBuilder.Build(f) })];

        return await this.OkPaginatedAsync(
            comLinks, resultado.Anterior, resultado.Proximo, page,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Obtém uma fase canônica pelo Id. Quando inexistente, responde 404 com o código de erro de não encontrado.</summary>
    [HttpGet("fases-canonicas/{id:guid}")]
    [EndpointName("ObterTipoDeFase")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "fase-canonica", Versions = [1])]
    [ProducesResponseType(typeof(FaseCanonicaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken cancellationToken)
    {
        Result<FaseCanonicaDto> resultado = await _queryBus
            .Send(new ObterFaseCanonicaPorIdQuery(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value! with { Links = _linksBuilder.Build(resultado.Value!) })
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>Cria uma nova fase canônica. Exige a permissão de manutenção. Idempotency-Key obrigatório (ADR-0027).</summary>
    [HttpPost("admin/fases-canonicas")]
    [EndpointName("CadastrarTipoDeFase")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.FasesCanonicasManter, ResourceTipo = ResourceTiposConfiguracao.FaseCanonica)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Criar(
        [FromBody] CriarFaseCanonicaCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<Guid> resultado = await _commandBus
            .Send(command, cancellationToken)
            .ConfigureAwait(false);

        return resultado.ToCreatedResult(this, nameof(ObterPorId), _mapper);
    }

    /// <summary>Atualiza um tipo de fase existente, substituindo tudo o que é editável pelo corpo. Enviam-se sempre o nome, a origem da data e os cinco sinalizadores (agrupaEtapas, permitePedidoDeReenvio, coletaInscricao, coletaSolicitacaoIsencao e organizadaEmChamadas); o que falta é recusado com 422. Descrição, base legal e unidade sugerida omitidas são apagadas. O código é imutável. Exige a permissão de manutenção.</summary>
    [HttpPut("admin/fases-canonicas/{id:guid}")]
    [EndpointName("AlterarTipoDeFase")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.FasesCanonicasManter, ResourceTipo = ResourceTiposConfiguracao.FaseCanonica)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Atualizar(
        Guid id,
        [FromBody] AtualizarFaseCanonicaCommand command,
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

    /// <summary>Remove (soft-delete) uma fase canônica. Exige a permissão de manutenção.</summary>
    [HttpDelete("admin/fases-canonicas/{id:guid}")]
    [EndpointName("ExcluirTipoDeFase")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.FasesCanonicasManter, ResourceTipo = ResourceTiposConfiguracao.FaseCanonica)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remover(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new RemoverFaseCanonicaCommand(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }
}
