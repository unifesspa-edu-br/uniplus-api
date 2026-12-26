namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.Commands.DocumentosAPublicar;
using Application.DTOs;
using Application.Queries.DocumentosAPublicar;

using Contracts.Requests;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Selecao.API.Authorization;

/// <summary>
/// Envio dos arquivos dos atos de uma fase pela unidade que a conduz, com os mesmos passos de
/// <see cref="DocumentosAPublicarController"/>: iniciar, enviar o arquivo direto ao armazenamento e confirmar. Só alcança o
/// que foi enviado para a fase da rota; o arquivo da unidade dona do processo e o de outra fase respondem como inexistentes.
/// </summary>
[ApiController]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/documentos-a-publicar")]
[Authorize]
[ExigePublicarDocumentosDaFase]
public sealed class DocumentosDaFaseAPublicarController(ICommandBus comandos, IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Lista os arquivos enviados para a fase, do mais recente para o mais antigo, com a situação de cada um. Devolve só
    /// metadados: nenhum endereço de armazenamento e nenhuma URL assinada.
    /// </summary>
    [HttpGet]
    [EndpointName("ListarDocumentosDaFaseAPublicar")]
    [VendorMediaType(Resource = "documento-a-publicar", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<DocumentoAPublicarDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken)
    {
        return this.ResponderLista(
            await consultas.Send(new ListarDocumentosAPublicarQuery(processoSeletivoId, Finalidade: null, FaseId: faseId), cancellationToken).ConfigureAwait(false),
            mapper);
    }

    /// <summary>
    /// Passo 1: cria o registro pendente do arquivo da fase e devolve a URL pré-assinada de PUT (validade curta), o
    /// <c>Content-Type</c> que o PUT envia e o id do documento. A finalidade é sempre a de documento de ato.
    /// </summary>
    [HttpPost]
    [EndpointName("IniciarEnvioDeDocumentoDaFaseAPublicar")]
    // O prazo da chave é o da URL devolvida: a resposta repetida depois dele traria uma URL vencida.
    [RequiresIdempotencyKey(TtlSeconds = PrazosDoArquivoEnviado.EnvioSegundos)]
    [ProducesResponseType(typeof(IniciarEnvioDoDocumentoAPublicarDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> IniciarEnvio(
        Guid processoSeletivoId, Guid faseId, [FromBody] IniciarEnvioDoDocumentoDaFaseRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return this.ResponderEnvioIniciado(
            await comandos.Send(
                new IniciarEnvioDoDocumentoAPublicarCommand(processoSeletivoId, Finalidade: null, request.NomeArquivo, request.TipoDeMidia, faseId),
                cancellationToken).ConfigureAwait(false),
            mapper);
    }

    /// <summary>Passo 3: confirma que o arquivo da fase foi enviado e pede a verificação dele.</summary>
    [HttpPost("{documentoAPublicarId:guid}/confirmacao")]
    [EndpointName("ConfirmarEnvioDeDocumentoDaFaseAPublicar")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(DocumentoAPublicarDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ConfirmarEnvio(
        Guid processoSeletivoId, Guid faseId, Guid documentoAPublicarId,
        [FromBody] ConfirmacaoDoDocumentoAPublicar request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return this.ResponderEnvioConfirmado(
            await comandos.Send(
                new ConfirmarEnvioDoDocumentoAPublicarCommand(processoSeletivoId, documentoAPublicarId, request.Etag, faseId),
                cancellationToken).ConfigureAwait(false),
            mapper);
    }

    /// <summary>Remove um arquivo da fase que ainda não foi publicado em ato.</summary>
    [HttpDelete("{documentoAPublicarId:guid}")]
    [EndpointName("RemoverDocumentoDaFaseAPublicar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Remover(
        Guid processoSeletivoId, Guid faseId, Guid documentoAPublicarId, CancellationToken cancellationToken)
    {
        return this.ResponderRemocao(
            await comandos.Send(new RemoverDocumentoAPublicarCommand(processoSeletivoId, documentoAPublicarId, faseId), cancellationToken).ConfigureAwait(false),
            mapper);
    }

    /// <summary>
    /// Emite o acesso de leitura a um arquivo da fase já confirmado, por URL assinada de validade curta. A leitura fica
    /// registrada antes de o endereço ser entregue.
    /// </summary>
    /// <remarks>
    /// A resposta carrega uma credencial de acesso ao arquivo e por isso vai com <c>no-store</c>: guardada em cache, ela
    /// continuaria abrindo o arquivo sem passar por autorização de novo.
    /// </remarks>
    [HttpGet("{documentoAPublicarId:guid}/acesso")]
    [EndpointName("ObterAcessoAoDocumentoDaFaseAPublicar")]
    [VendorMediaType(Resource = "acesso-documento-a-publicar", Versions = [1])]
    [ProducesResponseType(typeof(AcessoDocumentoAPublicarDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O acesso não pôde ser registrado (uniplus.autorizacao.registro_de_acesso.falha_ao_gravar), e o endereço não foi entregue.")]
    public async Task<IActionResult> Acesso(
        Guid processoSeletivoId, Guid faseId, Guid documentoAPublicarId, CancellationToken cancellationToken)
    {
        return this.ResponderAcesso(
            await consultas.Send(new ObterAcessoDocumentoAPublicarQuery(processoSeletivoId, documentoAPublicarId, faseId), cancellationToken)
                .ConfigureAwait(false),
            mapper);
    }
}
