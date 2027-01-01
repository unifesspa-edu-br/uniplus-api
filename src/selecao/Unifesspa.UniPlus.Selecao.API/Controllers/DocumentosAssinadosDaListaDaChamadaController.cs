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

/// <summary>O PDF da lista do resultado da chamada que volta com as assinaturas.</summary>
/// <remarks>
/// A permissão é a de publicar os documentos da fase na unidade que a conduz. O que não existe e o que a conta não pode ver recebem a
/// mesma recusa.
/// </remarks>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/chamadas/{chamadaId:guid}/produtos/{produtoId:guid}/resultado-preliminar/documentos-do-resultado/{documentoId:guid}/arquivos/{arquivoId:guid}/assinado")]
public sealed class DocumentosAssinadosDaListaDaChamadaController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper)
    : ControllerBase
{
    /// <summary>
    /// Inicia o envio de um PDF da lista do resultado com as assinaturas e devolve o endereço de PUT, de validade curta. Só o PDF é
    /// assinado. O mesmo arquivo recebe todas as assinaturas, e cada envio novo substitui o anterior só depois de confirmado.
    /// </summary>
    /// <remarks>
    /// Só se recebe assinado de PDF de documento pronto e de resultado ainda não publicado neste ciclo. A recusa mantém o envio anterior,
    /// quando houver, e nada é publicado.
    /// </remarks>
    [HttpPost]
    [EndpointName("IniciarEnvioDoAssinadoDaListaDaChamada")]
    [ExigePermissaoNaFase(PermissaoSelecao.DocumentosDaFasePublicar)]
    [RequiresIdempotencyKey(TtlSeconds = PrazosDoArquivoEnviado.EnvioSegundos)]
    [ProducesResponseType(typeof(IniciarEnvioDoAssinadoDto), StatusCodes.Status201Created,
        Description = "O envio do PDF assinado foi aberto; o endereço de PUT, de validade curta, e o identificador do envio estão no corpo.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest,
        Description = "Falta a Idempotency-Key (uniplus.idempotency.key_ausente) ou ela está malformada (uniplus.idempotency.key_malformada).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized,
        Description = "É preciso entrar na conta para enviar o PDF assinado.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden,
        Description = "A conta está inscrita no processo e não pode atuar nele (uniplus.auth.impedido_por_inscricao_no_processo).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
        Description = "A fase, a chamada, o produto, o documento ou o arquivo não existe, o documento não é desta chamada ou o arquivo não é um PDF dele, ou a conta não pode publicar os documentos da fase (uniplus.selecao.resultado_da_chamada.nao_encontrado ou uniplus.selecao.processo_seletivo.nao_encontrado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
        Description = "O resultado do item já foi publicado neste ciclo (uniplus.selecao.documento_do_resultado.resultado_ja_publicado), o processo mudou durante o envio (uniplus.concorrencia.conflito) ou outra requisição com a mesma Idempotency-Key ainda está em processamento (uniplus.idempotency.processing_conflict).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity,
        Description = "O documento não corresponde mais aos dados atuais (uniplus.selecao.documento_do_resultado.documento_desatualizado), o documento não está pronto (uniplus.selecao.documento_do_resultado.documento_nao_gerado) ou a mesma Idempotency-Key foi reusada com outro corpo (uniplus.idempotency.body_mismatch).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O servidor de identidade não respondeu, o armazenamento não gerou o endereço de envio ou a gravação não pôde ser concluída.")]
    public async Task<IActionResult> IniciarEnvio(
        [FromRoute] RotaDoArquivoDaListaDaChamada rota, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        Result<IniciarEnvioDoAssinadoDto> resultado = await commandBus.Send(new IniciarAssinadoDaListaCommand(
            rota.Lista(), rota.ArquivoId), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } envio ? StatusCode(StatusCodes.Status201Created, envio) : resultado.ToActionResult(mapper);
    }

    /// <summary>Confirma que o arquivo assinado chegou ao armazenamento e pede a verificação dele.</summary>
    /// <remarks>
    /// O envio confirmado fica em verificação até a comparação com o PDF gerado. Um envio novo substitui o anterior só depois de
    /// confirmado, e a recusa mantém o envio anterior.
    /// </remarks>
    [HttpPost("{assinadoId:guid}/confirmacao")]
    [EndpointName("ConfirmarEnvioDoAssinadoDaListaDaChamada")]
    [ExigePermissaoNaFase(PermissaoSelecao.DocumentosDaFasePublicar)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(AssinadoDoResultadoDto), StatusCodes.Status200OK,
        Description = "O envio foi confirmado e ficou em verificação; a situação e a validade estão no corpo.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest,
        Description = "Falta a Idempotency-Key (uniplus.idempotency.key_ausente) ou ela está malformada (uniplus.idempotency.key_malformada).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized,
        Description = "É preciso entrar na conta para confirmar o envio do PDF assinado.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden,
        Description = "A conta está inscrita no processo e não pode atuar nele (uniplus.auth.impedido_por_inscricao_no_processo).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
        Description = "A fase, a chamada, o produto, o documento, o arquivo ou o envio não existe, o documento não é desta chamada, o arquivo não é um PDF dele, o envio é de outro PDF, ou a conta não pode publicar os documentos da fase (uniplus.selecao.resultado_da_chamada.nao_encontrado ou uniplus.selecao.processo_seletivo.nao_encontrado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
        Description = "O resultado do item já foi publicado neste ciclo (uniplus.selecao.documento_do_resultado.resultado_ja_publicado), o processo mudou durante o envio (uniplus.concorrencia.conflito) ou outra requisição com a mesma Idempotency-Key ainda está em processamento (uniplus.idempotency.processing_conflict).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity,
        Description = "O documento não corresponde mais aos dados atuais (uniplus.selecao.documento_do_resultado.documento_desatualizado), o documento não está pronto (uniplus.selecao.documento_do_resultado.documento_nao_gerado), o envio não está pendente ou o ETag do arquivo enviado falta ou é inválido, ou a mesma Idempotency-Key foi reusada com outro corpo (uniplus.idempotency.body_mismatch).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O servidor de identidade não respondeu, ou a confirmação ou a mensagem de verificação não pôde ser gravada.")]
    public async Task<IActionResult> ConfirmarEnvio([FromRoute] RotaDoArquivoDaListaDaChamada rota,
        Guid assinadoId, [FromBody] ConfirmacaoDoDocumentoAPublicar request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        ArgumentNullException.ThrowIfNull(request);
        Result<AssinadoDoResultadoDto> resultado = await commandBus.Send(new ConfirmarAssinadoDaListaCommand(
            rota.Lista(), rota.ArquivoId, assinadoId, request.Etag),
            cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } assinado ? Ok(assinado) : resultado.ToActionResult(mapper);
    }

    /// <summary>Emite o endereço temporário de leitura do PDF assinado da lista do resultado da chamada.</summary>
    /// <remarks>
    /// Além da permissão de publicar os documentos da fase, exige consultar os dados identificadores e os dados sensíveis na unidade que
    /// conduz a fase; sem uma delas, o resultado não é encontrado. A leitura fica registrada para cada inscrição do arquivo antes de o
    /// endereço ser entregue, e só o envio confirmado e ainda disponível abre. A resposta é uma credencial de acesso ao arquivo e por isso
    /// vai com <c>no-store</c>.
    /// </remarks>
    [HttpGet("{assinadoId:guid}/acesso")]
    [EndpointName("ObterAcessoAoAssinadoDaListaDaChamada")]
    [ExigePermissaoNaFase(PermissaoSelecao.DocumentosDaFasePublicar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "acesso-documento-a-publicar", Versions = [1])]
    [ProducesResponseType(typeof(AcessoDocumentoAPublicarDto), StatusCodes.Status200OK,
        Description = "Endereço temporário de leitura do PDF assinado, válido por poucos minutos.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized,
        Description = "É preciso entrar na conta para abrir o PDF assinado.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden,
        Description = "A conta está inscrita no processo e não pode atuar nele (uniplus.auth.impedido_por_inscricao_no_processo).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
        Description = "A fase, a chamada, o produto, o documento, o arquivo ou o envio não existe, o documento não é desta chamada, o arquivo não é um PDF dele, o envio é de outro PDF, ou a conta não pode publicar os documentos da fase (uniplus.selecao.resultado_da_chamada.nao_encontrado) ou não tem as permissões de consultar os dados identificadores e os sensíveis na unidade da fase (uniplus.selecao.processo_seletivo.nao_encontrado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable,
        Description = "A versão pedida do formato da resposta não é aceita.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity,
        Description = "O documento não está pronto (uniplus.selecao.documento_do_resultado.documento_nao_gerado), o arquivo não está mais disponível (uniplus.selecao.documento_do_resultado.arquivo_apagado) ou o envio ainda não foi confirmado (uniplus.selecao.documento_a_publicar.nao_confirmado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O acesso ou a leitura não pôde ser registrado (uniplus.autorizacao.registro_de_acesso.falha_ao_gravar), e o endereço não foi entregue.")]
    public async Task<IActionResult> ObterAcesso(
        [FromRoute] RotaDoArquivoDaListaDaChamada rota, Guid assinadoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        Result<AcessoDocumentoAPublicarDto> resultado = await queryBus.Send(new ObterAcessoAoAssinadoDaListaQuery(
            rota.Lista(), rota.ArquivoId, assinadoId), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } acesso ? Ok(acesso) : resultado.ToActionResult(mapper);
    }
}
