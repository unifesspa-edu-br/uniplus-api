namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using System.ComponentModel;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

[ApiController]
[Authorize]
public sealed class ArquivosDosModelosDeDocumentoController(ICommandBus commands, IQueryBus queries, IDomainErrorMapper mapper) : ControllerBase
{
    [HttpPost("admin/modelos-documento/{id:guid}/arquivos")]
    [EndpointName("IniciarEnvioDeArquivoDoModeloDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ModelosDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.ModeloDocumento)]
    [RequiresIdempotencyKey(TtlSeconds = PrazosDoArquivoEnviado.EnvioSegundos)]
    [ProducesResponseType(typeof(EnvioDeArquivoDoModeloDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Iniciar(Guid id, [FromBody] EnvioDeArquivoDoModelo request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<EnvioDeArquivoDoModeloDto> resultado = await commands.Send(new IniciarEnvioDeArquivoDoModeloCommand(id, request.Formato, request.NomeArquivo), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? StatusCode(StatusCodes.Status201Created, resultado.Value) : resultado.ToActionResult(mapper);
    }

    [HttpPost("admin/modelos-documento/{id:guid}/arquivos/{arquivoId:guid}/confirmacao")]
    [EndpointName("ConfirmarArquivoDoModeloDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ModelosDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.ModeloDocumento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(ArquivoDoModeloDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Confirmar(Guid id, Guid arquivoId, [FromBody] ConfirmacaoDeArquivoDoModelo request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<ArquivoDoModeloDto> resultado = await commands.Send(new ConfirmarEnvioDeArquivoDoModeloCommand(id, arquivoId, request.Etag), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    [HttpDelete("admin/modelos-documento/{id:guid}/arquivos/{arquivoId:guid}")]
    [EndpointName("RetirarArquivoDoModeloDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ModelosDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.ModeloDocumento)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Retirar(Guid id, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result resultado = await commands.Send(new RetirarArquivoDoModeloCommand(id, arquivoId), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }

    [HttpGet("admin/modelos-documento/{id:guid}/arquivos/{arquivoId:guid}/acesso")]
    [EndpointName("ObterAcessoAoArquivoDoModeloDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ModelosDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.ModeloDocumento)]
    [VendorMediaType(Resource = "modelo-documento", Versions = [1])]
    [ProducesResponseType(typeof(AcessoArquivoDoModeloDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Acessar(Guid id, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result<AcessoArquivoDoModeloDto> resultado = await queries.Send(new ObterAcessoArquivoDoModeloQuery(id, arquivoId), cancellationToken).ConfigureAwait(false);
        Response.Headers.CacheControl = "no-store";
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }
}

public sealed record EnvioDeArquivoDoModelo(string? Formato, string? NomeArquivo);

public sealed record ConfirmacaoDeArquivoDoModelo(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Etag);
