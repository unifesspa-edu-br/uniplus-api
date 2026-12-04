namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ReferenciasReservaDemografica;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ReferenciasReservaDemografica;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Endpoints públicos de leitura (<c>GET /api/configuracao/referencias-reserva-demografica</c>,
/// <c>GET /api/configuracao/referencias-reserva-demografica/{id}</c>) e endpoints admin
/// (<c>POST/PUT/DELETE /api/configuracao/admin/referencias-reserva-demografica</c>) restritos à
/// permissão de manutenção (UNI-REQ-0065).
/// </summary>
[ApiController]
[Authorize]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "ASP.NET Core ControllerFeatureProvider só descobre controllers public.")]
public sealed class ReferenciasReservaDemograficaController : ControllerBase
{
    private const string ResourceTag = "referencias-reserva-demografica";

    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;
    private readonly IResourceLinksBuilder<ReferenciaReservaDemograficaDto> _linksBuilder;

    public ReferenciasReservaDemograficaController(
        ICommandBus commandBus,
        IQueryBus queryBus,
        IDomainErrorMapper mapper,
        IResourceLinksBuilder<ReferenciaReservaDemograficaDto> linksBuilder)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
        _linksBuilder = linksBuilder;
    }

    /// <summary>
    /// Lista as referências de reserva demográfica ativas, paginadas por cursor
    /// opaco bidirecional (ADR-0026 + ADR-0089). Navegação via header <c>Link</c>;
    /// cada item carrega seu <c>_links.self</c> (ADR-0029).
    /// </summary>
    [HttpGet("referencias-reserva-demografica")]
    [EndpointName("ListarReferenciasDaReservaDemografica")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "referencia-reserva-demografica", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<ReferenciaReservaDemograficaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(
        [FromCursor(ResourceTag)] PageRequest page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        ListarReferenciasReservaDemograficaResult resultado = await _queryBus
            .Send(new ListarReferenciasReservaDemograficaQuery(page.AfterSortKey, page.AfterId, page.Limit, page.Direction), cancellationToken)
            .ConfigureAwait(false);

        ReferenciaReservaDemograficaDto[] comLinks =
            [.. resultado.Items.Select(r => r with { Links = _linksBuilder.Build(r) })];

        return await this.OkPaginatedAsync(
            comLinks, resultado.Anterior, resultado.Proximo, page,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Obtém uma referência pelo Id. Responde 404 com o código do cadastro não encontrado quando inexistente.</summary>
    [HttpGet("referencias-reserva-demografica/{id:guid}")]
    [EndpointName("ObterReferenciaDaReservaDemografica")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "referencia-reserva-demografica", Versions = [1])]
    [ProducesResponseType(typeof(ReferenciaReservaDemograficaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken cancellationToken)
    {
        Result<ReferenciaReservaDemograficaDto> resultado = await _queryBus
            .Send(new ObterReferenciaReservaDemograficaPorIdQuery(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value! with { Links = _linksBuilder.Build(resultado.Value!) })
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>Cria uma nova referência. Exige a permissão de manutenção. Idempotency-Key obrigatório (ADR-0027).</summary>
    [HttpPost("admin/referencias-reserva-demografica")]
    [EndpointName("CadastrarReferenciaDaReservaDemografica")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ReferenciasReservaDemograficaManter, ResourceTipo = ResourceTiposConfiguracao.ReferenciaReservaDemografica)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Criar(
        [FromBody] CriarReferenciaReservaDemograficaCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<Guid> resultado = await _commandBus
            .Send(command, cancellationToken)
            .ConfigureAwait(false);

        return resultado.ToCreatedResult(this, nameof(ObterPorId), _mapper);
    }

    /// <summary>Atualiza uma referência existente. Exige a permissão de manutenção.</summary>
    [HttpPut("admin/referencias-reserva-demografica/{id:guid}")]
    [EndpointName("AlterarReferenciaDaReservaDemografica")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ReferenciasReservaDemograficaManter, ResourceTipo = ResourceTiposConfiguracao.ReferenciaReservaDemografica)]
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
        [FromBody] AtualizarReferenciaReservaDemograficaCommand command,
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

    /// <summary>Remove uma referência não citada por processo seletivo. Exige a permissão de manutenção.</summary>
    [HttpDelete("admin/referencias-reserva-demografica/{id:guid}")]
    [EndpointName("ExcluirReferenciaDaReservaDemografica")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ReferenciasReservaDemograficaManter, ResourceTipo = ResourceTiposConfiguracao.ReferenciaReservaDemografica)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remover(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new RemoverReferenciaReservaDemograficaCommand(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }
}
