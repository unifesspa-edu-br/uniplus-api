namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O documento do resultado que o sistema gera para um item do edital que decide a classificação.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/produtos-previstos/{produtoId:guid}/documentos-do-resultado")]
public sealed class DocumentosDoResultadoController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Pede a geração do documento do resultado. Responde 202 quando aceita o pedido ou já há geração em andamento com os mesmos dados, e
    /// 200 quando já há documento pronto com eles. A situação que vale é a do corpo, e a geração se acompanha pelo endereço de Location.
    /// Depois de uma falha ou de um descarte, o pedido com outra Idempotency-Key cria outro documento; com a mesma, repete a resposta anterior.
    /// </summary>
    [HttpPost]
    [EndpointName("PedirGeracaoDoDocumentoDoResultado")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.DocumentosDaFasePublicar)]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "documento-do-resultado", Versions = [1])]
    [ProducesResponseType(typeof(DocumentoDoResultadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(DocumentoDoResultadoDto), StatusCodes.Status202Accepted)]
    [EmiteHeader("Location", "Endereço para consultar o documento em geração.", Status = "202")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
        Description = "O resultado já foi publicado com cálculo neste ciclo (uniplus.selecao.documento_do_resultado.resultado_ja_publicado), os dados mudaram durante o pedido ou outra requisição com a mesma Idempotency-Key ainda está em processamento.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "Outra operação retém o processo além do limite de espera (uniplus.concorrencia.espera_esgotada): nada foi gravado, "
            + "mas a recusa fica guardada pela Idempotency-Key, e é preciso reler o estado do processo e enviar com uma nova chave. "
            + "O status também sai quando o servidor de identidade não respondeu ou o acesso não pôde ser registrado.")]
    public async Task<IActionResult> Pedir(Guid processoSeletivoId, Guid produtoId, CancellationToken cancellationToken)
    {
        ItemDaClassificacao item = ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext);
        Result<Guid> pedido = await commandBus.Send(
            new PedirDocumentoDoResultadoCommand(processoSeletivoId, item), cancellationToken).ConfigureAwait(false);
        if (pedido.IsFailure) return pedido.ToActionResult(mapper);
        Result<DocumentoDoResultadoDto> lido = await queryBus.Send(
            new ObterDocumentoDoResultadoQuery(processoSeletivoId, item, pedido.Value), cancellationToken).ConfigureAwait(false);
        if (lido.Value is not { } documento) return lido.ToActionResult(mapper);
        return documento.Situacao.Codigo == SituacaoDoDocumentoDoResultado.Pronto.Codigo()
            ? Ok(documento)
            : AcceptedAtAction(nameof(Obter), new { processoSeletivoId, produtoId, documentoId = documento.Id }, documento);
    }

    /// <summary>Consulta um documento do resultado e a situação da geração dele.</summary>
    [HttpGet("{documentoId:guid}")]
    [EndpointName("ObterDocumentoDoResultado")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.DocumentosDaFasePublicar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "documento-do-resultado", Versions = [1])]
    [ProducesResponseType(typeof(DocumentoDoResultadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O acesso não pôde ser registrado (uniplus.autorizacao.registro_de_acesso.falha_ao_gravar).")]
    public async Task<IActionResult> Obter(Guid processoSeletivoId, Guid produtoId, Guid documentoId, CancellationToken cancellationToken)
    {
        Result<DocumentoDoResultadoDto> resultado = await queryBus.Send(new ObterDocumentoDoResultadoQuery(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext), documentoId), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } documento ? Ok(documento) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Emite o endereço temporário de um arquivo do documento. Além da permissão de publicar os documentos da fase, exige consultar os dados
    /// identificadores e os dados sensíveis. A leitura fica registrada para cada inscrição do arquivo antes de o endereço ser entregue.
    /// </summary>
    [HttpGet("{documentoId:guid}/arquivos/{arquivoId:guid}/acesso")]
    [EndpointName("ObterAcessoAoArquivoDoDocumentoDoResultado")]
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
        Guid processoSeletivoId, Guid produtoId, Guid documentoId, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result<AcessoDocumentoAPublicarDto> resultado = await queryBus.Send(new ObterAcessoAoArquivoDoResultadoQuery(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext), documentoId, arquivoId), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } acesso ? Ok(acesso) : resultado.ToActionResult(mapper);
    }
}
