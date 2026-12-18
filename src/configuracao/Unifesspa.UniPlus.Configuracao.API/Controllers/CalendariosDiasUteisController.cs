namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.CalendariosDiasUteis;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Endpoints públicos de leitura (<c>GET /api/configuracao/calendarios-dias-uteis</c>,
/// <c>GET /api/configuracao/calendarios-dias-uteis/{id}</c>) e endpoints admin
/// (<c>POST/DELETE /api/configuracao/admin/calendarios-dias-uteis</c>,
/// <c>POST .../{id}/vigente</c>) restritos à permissão de manutenção (UNI-REQ-0116).
/// </summary>
[ApiController]
[Authorize]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "ASP.NET Core ControllerFeatureProvider só descobre controllers public.")]
public sealed class CalendariosDiasUteisController : ControllerBase
{
    private const string ResourceTag = "calendarios-dias-uteis";

    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;
    private readonly IResourceLinksBuilder<CalendarioDiasUteisResumoDto> _resumoLinksBuilder;
    private readonly IResourceLinksBuilder<CalendarioDiasUteisDto> _linksBuilder;

    public CalendariosDiasUteisController(
        ICommandBus commandBus,
        IQueryBus queryBus,
        IDomainErrorMapper mapper,
        IResourceLinksBuilder<CalendarioDiasUteisResumoDto> resumoLinksBuilder,
        IResourceLinksBuilder<CalendarioDiasUteisDto> linksBuilder)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
        _resumoLinksBuilder = resumoLinksBuilder;
        _linksBuilder = linksBuilder;
    }

    /// <summary>
    /// Lista os calendários de dias úteis vivos, paginados por cursor
    /// opaco bidirecional (ADR-0026 + ADR-0089). Não inclui os dias não úteis —
    /// use <see cref="ObterPorId"/> para o calendário completo.
    /// </summary>
    [HttpGet("calendarios-dias-uteis")]
    [EndpointName("ListarCalendariosDeDiasUteis")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "calendario-dias-uteis", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<CalendarioDiasUteisResumoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(
        [FromCursor(ResourceTag)] PageRequest page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        ListarCalendariosDiasUteisResult resultado = await _queryBus
            .Send(new ListarCalendariosDiasUteisQuery(page.AfterSortKey, page.AfterId, page.Limit, page.Direction), cancellationToken)
            .ConfigureAwait(false);

        CalendarioDiasUteisResumoDto[] comLinks =
            [.. resultado.Items.Select(c => c with { Links = _resumoLinksBuilder.Build(c) })];

        return await this.OkPaginatedAsync(
            comLinks, resultado.Anterior, resultado.Proximo, page,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Obtém um calendário pelo Id, com a lista completa de dias não úteis. Quando inexistente, responde 404 com o código de erro de não encontrado.</summary>
    [HttpGet("calendarios-dias-uteis/{id:guid}")]
    [EndpointName("ObterCalendarioDeDiasUteis")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "calendario-dias-uteis", Versions = [1])]
    [ProducesResponseType(typeof(CalendarioDiasUteisDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken cancellationToken)
    {
        Result<CalendarioDiasUteisDto> resultado = await _queryBus
            .Send(new ObterCalendarioDiasUteisPorIdQuery(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value! with { Links = _linksBuilder.Build(resultado.Value!) })
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>Cria um novo calendário (nasce não vigente), com início e fim inclusivos da cobertura em YYYY-MM-DD. Exige a permissão de manutenção. Idempotency-Key obrigatório (ADR-0027).</summary>
    [HttpPost("admin/calendarios-dias-uteis")]
    [EndpointName("CadastrarCalendarioDeDiasUteis")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.CalendariosDiasUteisManter, ResourceTipo = ResourceTiposConfiguracao.CalendarioDiasUteis)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Criar(
        [FromBody] CriarCalendarioDiasUteisCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<Guid> resultado = await _commandBus
            .Send(command, cancellationToken)
            .ConfigureAwait(false);

        return resultado.ToCreatedResult(this, nameof(ObterPorId), _mapper);
    }

    /// <summary>Torna o calendário o vigente, desmarcando o anterior. Exige a permissão de manutenção.</summary>
    [HttpPost("admin/calendarios-dias-uteis/{id:guid}/vigente")]
    [EndpointName("MarcarCalendarioDeDiasUteisComoVigente")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.CalendariosDiasUteisManter, ResourceTipo = ResourceTiposConfiguracao.CalendarioDiasUteis)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> MarcarVigente(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new MarcarVigenteCalendarioDiasUteisCommand(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Inclui uma data não útil num calendário já existente (vigente ou rascunho),
    /// preservando id, versão e as datas já cadastradas — sem criar um novo calendário.
    /// Exige a permissão de manutenção. Idempotency-Key obrigatório
    /// (ADR-0027).
    /// </summary>
    [HttpPost("admin/calendarios-dias-uteis/{id:guid}/dias-nao-uteis")]
    [EndpointName("IncluirDiaNaoUtilNoCalendario")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.CalendariosDiasUteisManter, ResourceTipo = ResourceTiposConfiguracao.CalendarioDiasUteis)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(CalendarioDiasUteisDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> IncluirDiaNaoUtil(
        Guid id,
        [FromBody] DiaNaoUtilCommandItem? item,
        CancellationToken cancellationToken)
    {
        Result<CalendarioDiasUteisDto> resultado = await _commandBus
            .Send(new IncluirDiaNaoUtilCommand(id, item), cancellationToken)
            .ConfigureAwait(false);

        if (resultado.IsSuccess)
        {
            CalendarioDiasUteisDto comLinks = resultado.Value! with { Links = _linksBuilder.Build(resultado.Value!) };
            return Ok(comLinks);
        }

        return resultado.ToActionResult(_mapper);
    }

    /// <summary>Remove (soft-delete) um calendário não vigente. Exige a permissão de manutenção.</summary>
    [HttpDelete("admin/calendarios-dias-uteis/{id:guid}")]
    [EndpointName("ExcluirCalendarioDeDiasUteis")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.CalendariosDiasUteisManter, ResourceTipo = ResourceTiposConfiguracao.CalendarioDiasUteis)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remover(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new RemoverCalendarioDiasUteisCommand(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }
}
