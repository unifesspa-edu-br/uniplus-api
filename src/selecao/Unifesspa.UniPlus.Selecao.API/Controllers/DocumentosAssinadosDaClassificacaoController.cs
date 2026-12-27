namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>O PDF do resultado da classificação que volta com as assinaturas.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/produtos-previstos/{produtoId:guid}/documentos-do-resultado/{documentoId:guid}/arquivos/{arquivoId:guid}/assinado")]
public sealed class DocumentosAssinadosDaClassificacaoController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper)
    : ControllerBase
{
    /// <summary>
    /// Inicia o envio de um PDF do documento com as assinaturas e devolve o endereço de PUT, de validade curta. Só o PDF é assinado. O mesmo
    /// arquivo recebe todas as assinaturas, e cada envio novo substitui o anterior só depois de confirmado.
    /// </summary>
    [HttpPost]
    [EndpointName("IniciarEnvioDoAssinadoDoDocumentoDoResultado")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.DocumentosDaFasePublicar)]
    [RequiresIdempotencyKey(TtlSeconds = PrazosDoArquivoEnviado.EnvioSegundos)]
    [ProducesResponseType(typeof(IniciarEnvioDoAssinadoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity,
        Description = "O documento pode estar desatualizado (uniplus.selecao.documento_do_resultado.documento_desatualizado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> IniciarEnvio(
        Guid processoSeletivoId, Guid produtoId, Guid documentoId, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result<IniciarEnvioDoAssinadoDto> resultado = await commandBus.Send(new IniciarEnvioDoAssinadoCommand(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext), documentoId, arquivoId), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } envio ? StatusCode(StatusCodes.Status201Created, envio) : resultado.ToActionResult(mapper);
    }

    /// <summary>Confirma que o arquivo chegou ao armazenamento e pede a verificação dele.</summary>
    [HttpPost("{assinadoId:guid}/confirmacao")]
    [EndpointName("ConfirmarEnvioDoAssinadoDoDocumentoDoResultado")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.DocumentosDaFasePublicar)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(AssinadoDoResultadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity,
        Description = "O documento pode estar desatualizado (uniplus.selecao.documento_do_resultado.documento_desatualizado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ConfirmarEnvio(Guid processoSeletivoId, Guid produtoId, Guid documentoId, Guid arquivoId,
        Guid assinadoId, [FromBody] ConfirmacaoDoDocumentoAPublicar request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<AssinadoDoResultadoDto> resultado = await commandBus.Send(new ConfirmarEnvioDoAssinadoCommand(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext), documentoId, arquivoId, assinadoId, request.Etag),
            cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } assinado ? Ok(assinado) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Emite o endereço temporário do PDF assinado. Além da permissão de publicar os documentos da fase, exige consultar os dados
    /// identificadores e os dados sensíveis. A leitura fica registrada para cada inscrição do arquivo antes de o endereço ser entregue.
    /// </summary>
    [HttpGet("{assinadoId:guid}/acesso")]
    [EndpointName("ObterAcessoAoAssinadoDoDocumentoDoResultado")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.DocumentosDaFasePublicar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "acesso-documento-a-publicar", Versions = [1])]
    [ProducesResponseType(typeof(AcessoDocumentoAPublicarDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O acesso ou a leitura não pôde ser registrado (uniplus.autorizacao.registro_de_acesso.falha_ao_gravar), e o endereço não foi entregue.")]
    public async Task<IActionResult> ObterAcesso(
        Guid processoSeletivoId, Guid produtoId, Guid documentoId, Guid arquivoId, Guid assinadoId, CancellationToken cancellationToken)
    {
        Result<AcessoDocumentoAPublicarDto> resultado = await queryBus.Send(new ObterAcessoAoAssinadoDoResultadoQuery(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext), documentoId, arquivoId, assinadoId),
            cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } acesso ? Ok(acesso) : resultado.ToActionResult(mapper);
    }
}
