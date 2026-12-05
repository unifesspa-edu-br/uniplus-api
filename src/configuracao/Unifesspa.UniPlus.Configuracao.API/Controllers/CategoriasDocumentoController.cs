namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CategoriasDocumento;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.CategoriasDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Endpoints públicos de leitura (<c>GET /api/configuracao/categorias-documento</c>,
/// <c>GET /api/configuracao/categorias-documento/{id}</c>) e endpoints admin
/// (<c>POST/PUT/DELETE /api/configuracao/admin/categorias-documento</c>) restritos
/// à permissão de manutenção (UNI-REQ-0013).
/// </summary>
[ApiController]
[Authorize]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "ASP.NET Core ControllerFeatureProvider só descobre controllers public.")]
public sealed class CategoriasDocumentoController : ControllerBase
{
    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;
    private readonly IResourceLinksBuilder<CategoriaDocumentoDto> _linksBuilder;

    public CategoriasDocumentoController(
        ICommandBus commandBus,
        IQueryBus queryBus,
        IDomainErrorMapper mapper,
        IResourceLinksBuilder<CategoriaDocumentoDto> linksBuilder)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
        _linksBuilder = linksBuilder;
    }

    /// <summary>
    /// Lista o catálogo de categorias vivas, na ordem de exibição decidida pelo
    /// operador (<c>ordem</c>, com o código como desempate). Conjunto de
    /// referência fechado e de baixo volume, portanto não paginado — cada item
    /// carrega seu <c>_links.self</c> (ADR-0029).
    /// </summary>
    [HttpGet("categorias-documento")]
    [EndpointName("ListarCategoriasDeDocumento")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "categoria-documento", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<CategoriaDocumentoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken)
    {
        ListarCategoriasDocumentoResult resultado = await _queryBus
            .Send(new ListarCategoriasDocumentoQuery(), cancellationToken)
            .ConfigureAwait(false);

        CategoriaDocumentoDto[] comLinks =
            [.. resultado.Itens.Select(c => c with { Links = _linksBuilder.Build(c) })];

        return Ok(comLinks);
    }

    /// <summary>Obtém uma categoria pelo Id. Quando inexistente, responde 404 com o código de erro de não encontrado.</summary>
    [HttpGet("categorias-documento/{id:guid}")]
    [EndpointName("ObterCategoriaDeDocumento")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "categoria-documento", Versions = [1])]
    [ProducesResponseType(typeof(CategoriaDocumentoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken cancellationToken)
    {
        Result<CategoriaDocumentoDto> resultado = await _queryBus
            .Send(new ObterCategoriaDocumentoPorIdQuery(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value! with { Links = _linksBuilder.Build(resultado.Value!) })
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>Cria uma nova categoria. Exige a permissão de manutenção. Idempotency-Key obrigatório (ADR-0027).</summary>
    [HttpPost("admin/categorias-documento")]
    [EndpointName("CadastrarCategoriaDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.CategoriasDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.CategoriaDocumento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Criar(
        [FromBody] CriarCategoriaDocumentoCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<Guid> resultado = await _commandBus
            .Send(command, cancellationToken)
            .ConfigureAwait(false);

        return resultado.ToCreatedResult(this, nameof(ObterPorId), _mapper);
    }

    /// <summary>Atualiza uma categoria existente. Exige a permissão de manutenção.</summary>
    [HttpPut("admin/categorias-documento/{id:guid}")]
    [EndpointName("AlterarCategoriaDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.CategoriasDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.CategoriaDocumento)]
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
        [FromBody] AtualizarCategoriaDocumentoCommand command,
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

    /// <summary>Remove uma categoria quando não é citada por processo seletivo. Exige a permissão de manutenção.</summary>
    [HttpDelete("admin/categorias-documento/{id:guid}")]
    [EndpointName("ExcluirCategoriaDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.CategoriasDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.CategoriaDocumento)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remover(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new RemoverCategoriaDocumentoCommand(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }
}
