namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

/// <summary>
/// Os documentos que a pessoa envia no próprio recurso, antes ou depois de apresentá-lo, enquanto o prazo está aberto. O envio segue os
/// três passos do documento da inscrição: iniciar, PUT direto ao armazenamento e confirmar. O arquivo que não é do recurso da pessoa
/// neste prazo responde 404.
/// </summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{id:guid}/inscricao/recursos/{prazoId:guid}/documentos")]
public sealed class DocumentosDoRecursoController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    private readonly ICommandBus _commandBus = commandBus;
    private readonly IQueryBus _queryBus = queryBus;
    private readonly IDomainErrorMapper _mapper = mapper;

    /// <summary>
    /// Passo 1: confere o prazo, o direito de recorrer e o documento, e devolve a URL pré-assinada de PUT, de validade curta. Os
    /// arquivos da mesma exigência ficam no mesmo documento.
    /// </summary>
    [HttpPost("envios")]
    [EndpointName("IniciarEnvioDeDocumentoDoRecurso")]
    // A repetição com a mesma chave não pode devolver uma URL já vencida: a resposta guardada vale o mesmo tempo que a URL.
    [RequiresIdempotencyKey(TtlSeconds = PrazosDoArquivoEnviado.EnvioSegundos)]
    [ProducesResponseType(typeof(IniciarEnvioDeDocumentoDaInscricaoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [EmiteEsperaEsgotadaPelaTrava]
    public async Task<IActionResult> IniciarEnvio(
        Guid id, Guid prazoId, [FromBody] IniciarEnvioDeDocumentoDoRecursoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _commandBus.Send(
            new IniciarEnvioDeDocumentoDoRecursoCommand(id, prazoId, request.ExigenciaId, request.TipoDeMidia, request.TamanhoBytes, request.OcorrenciaId),
            cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess ? StatusCode(StatusCodes.Status201Created, resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>Passo 3: a pessoa informa o <c>ETag</c> que o PUT devolveu, e o arquivo entra em verificação.</summary>
    [HttpPost("envios/{arquivoId:guid}/confirmacao")]
    [EndpointName("ConfirmarEnvioDeDocumentoDoRecurso")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(ArquivoDaApresentacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [EmiteEsperaEsgotadaPelaTrava]
    public async Task<IActionResult> ConfirmarEnvio(
        Guid id, Guid prazoId, Guid arquivoId, [FromBody] ConfirmarEnvioDeDocumentoDaInscricaoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<ArquivoDaApresentacaoDto> resultado = await _commandBus.Send(
            new ConfirmarEnvioDeDocumentoDoRecursoCommand(id, prazoId, arquivoId, request.Etag ?? string.Empty), cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Emite a URL pré-assinada, de validade curta, para baixar o arquivo verificado, inclusive o retirado que consta de versão enviada.
    /// O não verificado e o recusado respondem 422. A URL é credencial de acesso, então a resposta vai com <c>no-store</c>.
    /// </summary>
    [HttpGet("arquivos/{arquivoId:guid}/acesso")]
    [EndpointName("ObterAcessoAoArquivoDoRecurso")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "acesso-arquivo-do-candidato", Versions = [1])]
    [ProducesResponseType(typeof(AcessoArquivoDoCandidatoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Acesso(Guid id, Guid prazoId, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result<AcessoArquivoDoCandidatoDto> resultado = await _queryBus
            .Send(new ObterAcessoAoArquivoDoRecursoQuery(id, prazoId, arquivoId), cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Retira o arquivo enquanto o prazo está aberto. O que nunca constou de versão do recurso é apagado; o que consta continua guardado
    /// e só pode ser retirado depois da verificação (409 enquanto ela não termina). O já retirado responde 204.
    /// </summary>
    [HttpDelete("arquivos/{arquivoId:guid}")]
    [EndpointName("RetirarArquivoDoRecurso")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [EmiteEsperaEsgotadaPelaTrava]
    public async Task<IActionResult> RetirarArquivo(Guid id, Guid prazoId, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new RetirarArquivoDoRecursoCommand(id, prazoId, arquivoId), cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }
}
