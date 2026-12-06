namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

[ApiController]
[Authorize]
public sealed class ModelosDeDocumentoController(ICommandBus commands, IQueryBus queries, IDomainErrorMapper mapper) : ControllerBase
{
    private const string ResourceTag = "admin-modelos-documento";

    [HttpGet("admin/modelos-documento")]
    [EndpointName("ListarModelosDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ModelosDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.ModeloDocumento)]
    [VendorMediaType(Resource = "modelo-documento", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<ModeloDeDocumentoDoCadastroDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar([FromCursor(ResourceTag)] PageRequest page, [FromQuery] Guid? tipoDeDocumentoId = null,
        [FromQuery] string? situacao = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (!TentarLerSituacao(situacao, out SituacaoDoModeloDeDocumento? filtro))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Situação inválida", detail: "Informe ATIVO ou INATIVO.");
        ListarModelosDeDocumentoResult resultado = await queries.Send(new ListarModelosDeDocumentoQuery(
            new(tipoDeDocumentoId, filtro), page.AfterSortKey, page.AfterId, page.Limit, page.Direction), cancellationToken).ConfigureAwait(false);
        return await this.OkPaginatedAsync(resultado.Items, resultado.Anterior, resultado.Proximo, page, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static bool TentarLerSituacao(string? codigo, out SituacaoDoModeloDeDocumento? situacao)
    {
        situacao = null;
        if (codigo is null) return true;
        if (!CatalogoDe<SituacaoDoModeloDeDocumento>.TentarObter(codigo, out SituacaoDoModeloDeDocumento valor)) return false;
        situacao = valor;
        return true;
    }

    [HttpGet("admin/modelos-documento/{id:guid}")]
    [EndpointName("ObterModeloDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ModelosDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.ModeloDocumento)]
    [VendorMediaType(Resource = "modelo-documento", Versions = [1])]
    [ProducesResponseType(typeof(ModeloDeDocumentoDoCadastroDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken)
    {
        Result<ModeloDeDocumentoDoCadastroDto> resultado = await queries.Send(new ObterModeloDeDocumentoQuery(id), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    [HttpPost("admin/modelos-documento")]
    [EndpointName("CadastrarModeloDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ModelosDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.ModeloDocumento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    public async Task<IActionResult> Cadastrar([FromBody] CadastrarModeloDeDocumentoCommand command, CancellationToken cancellationToken)
    {
        Result<Guid> resultado = await commands.Send(command, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? CreatedAtAction(nameof(Obter), new { id = resultado.Value }, resultado.Value) : resultado.ToActionResult(mapper);
    }

    [HttpPut("admin/modelos-documento/{id:guid}")]
    [EndpointName("AlterarModeloDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ModelosDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.ModeloDocumento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Alterar(Guid id, [FromBody] DeclaracaoDeModeloDeDocumento request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result resultado = await commands.Send(new AlterarModeloDeDocumentoCommand(id, request.Nome, request.Descricao, request.TipoDeDocumentoId), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }

    [HttpPost("admin/modelos-documento/{id:guid}/ativacao")]
    [EndpointName("AtivarModeloDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ModelosDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.ModeloDocumento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Ativar(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await commands.Send(new AtivarModeloDeDocumentoCommand(id), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }

    [HttpPost("admin/modelos-documento/{id:guid}/inativacao")]
    [EndpointName("InativarModeloDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ModelosDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.ModeloDocumento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Inativar(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await commands.Send(new InativarModeloDeDocumentoCommand(id), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }
}

public sealed record DeclaracaoDeModeloDeDocumento(string? Nome, [property: JsonRequired] string? Descricao, Guid? TipoDeDocumentoId);
