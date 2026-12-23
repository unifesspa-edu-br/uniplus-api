namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.Commands.Convocacoes;
using Application.DTOs;

using Contracts.Requests;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Os documentos que a pessoa convocada envia para atender as exigências de um formulário da convocação. O fluxo é o dos
/// documentos da inscrição: iniciar (aqui), PUT direto ao armazenamento (fora da API) e confirmar (aqui), que põe o arquivo em
/// verificação. A inscrição é a do dono do token, resolvida pelo CPF do claim. Os três atos mudam o <c>ETag</c> do formulário
/// sem devolvê-lo: releia o formulário antes de guardar o rascunho, ou o <c>PUT</c> responde 412.
/// </summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/formularios/{codigo}/documentos")]
public sealed class DocumentosDaConvocacaoController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Passo 1: confere o prazo do formulário, a exigência e a pessoa do grupo, que precisa estar salva no rascunho, e devolve
    /// a URL pré-assinada de PUT (validade curta), o <c>Content-Type</c> que o PUT envia, o id do arquivo e o da apresentação.
    /// Muda o <c>ETag</c> do formulário sem devolvê-lo: releia o formulário antes de guardar o rascunho, ou o <c>PUT</c>
    /// responde 412.
    /// </summary>
    [HttpPost("envios")]
    [EndpointName("IniciarEnvioDeDocumentoDaConvocacao")]
    // TTL alinhado ao da URL pré-assinada devolvida: um replay depois dela expirar devolveria uma URL inutilizável.
    [RequiresIdempotencyKey(TtlSeconds = PrazosDoArquivoEnviado.EnvioSegundos)]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(IniciarEnvioDeDocumentoDaInscricaoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
        Description = "A inscrição foi alterada por uma operação simultânea (uniplus.selecao.documento_da_inscricao.inscricao_alterada), ou outra requisição com a mesma Idempotency-Key ainda está em processamento (uniplus.idempotency.processing_conflict). Repita depois com a MESMA chave. Concluída a operação anterior, a repetição recebe em replay o resultado dela quando guardável; caso contrário, a reserva é liberada e a repetição executa de novo.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> IniciarEnvio(
        Guid id, Guid convocacaoId, string codigo, [FromBody] IniciarEnvioDeDocumentoDaInscricaoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await commandBus
            .Send(
                new IniciarEnvioDeDocumentoNaConvocacaoCommand(id, new(convocacaoId, codigo),
                    request.ExigenciaId, request.OcorrenciaId, request.ApresentacaoId, request.TipoDeMidia, request.TamanhoBytes),
                cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? StatusCode(StatusCodes.Status201Created, resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Passo 3: a pessoa informa o <c>ETag</c> que o PUT devolveu, no prazo do formulário, e a API põe o arquivo em
    /// verificação. Muda o <c>ETag</c> do formulário sem devolvê-lo: releia o formulário antes de guardar o rascunho, ou o
    /// <c>PUT</c> responde 412. Arquivo de outra inscrição ou de outro formulário responde 404.
    /// </summary>
    [HttpPost("envios/{arquivoId:guid}/confirmacao")]
    [EndpointName("ConfirmarEnvioDeDocumentoDaConvocacao")]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(ArquivoDaApresentacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ConfirmarEnvio(
        Guid id, Guid convocacaoId, string codigo, Guid arquivoId,
        [FromBody] ConfirmarEnvioDeDocumentoDaInscricaoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<ArquivoDaApresentacaoDto> resultado = await commandBus
            .Send(new ConfirmarEnvioDeDocumentoNaConvocacaoCommand(id, new(convocacaoId, codigo), arquivoId, request.Etag ?? string.Empty),
                cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Remove o arquivo enquanto o prazo do formulário estiver aberto; fora dele, responde 422 com envio_fora_do_prazo. Muda o
    /// <c>ETag</c> do formulário sem devolvê-lo: releia o formulário antes de guardar o rascunho, ou o <c>PUT</c> responde
    /// 412. Arquivo de outra inscrição ou de outro formulário, ou já removido, responde 404.
    /// </summary>
    [HttpDelete("arquivos/{arquivoId:guid}")]
    [EndpointName("RemoverArquivoDaConvocacao")]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RemoverArquivo(
        Guid id, Guid convocacaoId, string codigo, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result resultado = await commandBus
            .Send(new RemoverArquivoDaConvocacaoCommand(id, new(convocacaoId, codigo), arquivoId), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }
}
