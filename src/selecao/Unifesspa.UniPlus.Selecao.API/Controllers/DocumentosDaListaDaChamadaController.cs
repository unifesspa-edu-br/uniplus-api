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
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Pedido e consulta da lista do resultado preliminar de uma chamada.</summary>
/// <remarks>
/// A permissão é a de publicar os documentos da fase na unidade que a conduz. O que não existe e o que a conta não pode ver recebem a
/// mesma recusa.
/// </remarks>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/chamadas/{chamadaId:guid}/produtos/{produtoId:guid}/resultado-preliminar/documentos-do-resultado")]
public sealed class DocumentosDaListaDaChamadaController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Pede a geração da lista do resultado preliminar da chamada. Responde 202 quando aceita o pedido ou já há geração em andamento com os
    /// mesmos dados, e 200 quando já há lista pronta com eles. A situação que vale é a do corpo, e a geração se acompanha pelo endereço de
    /// Location. Com a mesma Idempotency-Key, o pedido repete a resposta anterior.
    /// </summary>
    /// <remarks>
    /// Só se pede a lista depois do fim do envio, com todas as pessoas encaminhadas às bancas, todas as análises concluídas e assinantes
    /// aptos na emissão; as recusas independentes saem juntas. Nada é publicado, e a lista pronta que deixa de corresponder aos dados
    /// atuais não vale mais.
    /// </remarks>
    [HttpPost]
    [EndpointName("PedirListaDaChamada")]
    [ExigePermissaoNaFase(PermissaoSelecao.DocumentosDaFasePublicar)]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "documento-do-resultado", Versions = [1])]
    [ProducesResponseType(typeof(DocumentoDoResultadoDto), StatusCodes.Status200OK,
        Description = "A lista já está pronta com os mesmos dados.")]
    [ProducesResponseType(typeof(DocumentoDoResultadoDto), StatusCodes.Status202Accepted,
        Description = "A lista foi aceita para geração ou já está em geração com os mesmos dados; a situação vem no corpo e o endereço de consulta, em Location.")]
    [EmiteHeader("Location", "Endereço para consultar o documento em geração.", Status = "202")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest,
        Description = "Falta a Idempotency-Key (uniplus.idempotency.key_ausente) ou ela está malformada (uniplus.idempotency.key_malformada).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized,
        Description = "É preciso entrar na conta para pedir a lista.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden,
        Description = "A conta não pode publicar os documentos das fases deste processo.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
        Description = "A fase, a chamada ou o produto não existe, ou a conta não pode publicar os documentos da fase (uniplus.selecao.resultado_da_chamada.nao_encontrado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable,
        Description = "A versão pedida do formato da resposta não é aceita.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
        Description = "A configuração do edital mudou durante o pedido (uniplus.selecao.ato_da_banca.configuracao_mudou), o resultado mudou enquanto a lista era pedida (uniplus.concorrencia.conflito) ou outra requisição com a mesma Idempotency-Key ainda está em processamento (uniplus.idempotency.processing_conflict).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity,
        Description = "O envio ainda está aberto (uniplus.selecao.resultado_da_chamada.envio_em_aberto), há convocado sem banca (uniplus.selecao.resultado_da_chamada.encaminhamento_pendente), falta avaliação (uniplus.selecao.resultado_da_chamada.avaliacao_pendente), falta assinante apto, o resultado já foi publicado (uniplus.selecao.resultado_da_chamada.correcao_nao_disponivel) ou a mesma Idempotency-Key foi reusada com outro corpo (uniplus.idempotency.body_mismatch).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "Outra operação retém o processo além do limite de espera (uniplus.concorrencia.espera_esgotada): nada foi gravado, "
            + "mas a recusa fica guardada pela Idempotency-Key, e é preciso reler o estado do processo e enviar com uma nova chave. "
            + "O status também sai quando o servidor de identidade não respondeu ou o acesso não pôde ser registrado.")]
    public async Task<IActionResult> Pedir(Guid processoSeletivoId, Guid faseId, Guid chamadaId, Guid produtoId, CancellationToken cancellationToken)
    {
        Result<Guid> pedido = await commandBus.Send(new PedirListaDaChamadaCommand(processoSeletivoId, faseId, chamadaId, produtoId), cancellationToken)
            .ConfigureAwait(false);
        if (pedido.IsFailure) return pedido.ToActionResult(mapper);
        Result<DocumentoDoResultadoDto> lido = await queryBus.Send(new ObterListaDaChamadaQuery(processoSeletivoId, faseId, chamadaId,
            produtoId, pedido.Value), cancellationToken).ConfigureAwait(false);
        if (lido.Value is not { } documento) return lido.ToActionResult(mapper);
        return documento.Situacao.Codigo == SituacaoDoDocumentoDoResultado.Pronto.Codigo()
            ? Ok(documento)
            : AcceptedAtAction(nameof(Obter), new { processoSeletivoId, faseId, chamadaId, produtoId, documentoId = documento.Id }, documento);
    }

    /// <summary>Consulta a lista do resultado da chamada e a situação da geração dela.</summary>
    /// <remarks>
    /// A lista traz o número de inscrição, a forma pública do nome, o curso da convocação, a situação de cada análise e, na indeferida, o
    /// motivo com os itens do edital. Nenhum outro dado de pessoa sai.
    /// </remarks>
    [HttpGet("{documentoId:guid}")]
    [EndpointName("ObterListaDaChamada")]
    [ExigePermissaoNaFase(PermissaoSelecao.DocumentosDaFasePublicar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "documento-do-resultado", Versions = [1])]
    [ProducesResponseType(typeof(DocumentoDoResultadoDto), StatusCodes.Status200OK,
        Description = "A lista do resultado da chamada e a situação da geração dela.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized,
        Description = "É preciso entrar na conta para consultar a lista.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden,
        Description = "A conta não pode publicar os documentos das fases deste processo.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
        Description = "A fase, a chamada, o produto ou o documento não existe, ou a conta não pode publicar os documentos da fase (uniplus.selecao.resultado_da_chamada.nao_encontrado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable,
        Description = "A versão pedida do formato da resposta não é aceita.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O acesso não pôde ser registrado (uniplus.autorizacao.registro_de_acesso.falha_ao_gravar), e a lista não foi entregue.")]
    public async Task<IActionResult> Obter(Guid processoSeletivoId, Guid faseId, Guid chamadaId, Guid produtoId, Guid documentoId, CancellationToken cancellationToken)
    {
        Result<DocumentoDoResultadoDto> resultado = await queryBus.Send(new ObterListaDaChamadaQuery(
            processoSeletivoId, faseId, chamadaId, produtoId, documentoId), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } documento ? Ok(documento) : resultado.ToActionResult(mapper);
    }

    /// <summary>Emite o endereço temporário de leitura de um arquivo da lista do resultado da chamada.</summary>
    /// <remarks>
    /// Além da permissão de publicar os documentos da fase, exige consultar os dados identificadores e os dados sensíveis na unidade que
    /// conduz a fase; sem uma delas, o resultado não é encontrado. A leitura fica registrada para cada inscrição do arquivo antes de o
    /// endereço ser entregue. A resposta é uma credencial de acesso ao arquivo e por isso vai com <c>no-store</c>.
    /// </remarks>
    [HttpGet("{documentoId:guid}/arquivos/{arquivoId:guid}/acesso")]
    [EndpointName("ObterAcessoAoArquivoDaListaDaChamada")]
    [ExigePermissaoNaFase(PermissaoSelecao.DocumentosDaFasePublicar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "acesso-documento-a-publicar", Versions = [1])]
    [ProducesResponseType(typeof(AcessoDocumentoAPublicarDto), StatusCodes.Status200OK,
        Description = "Endereço temporário de leitura do arquivo, válido por poucos minutos.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized,
        Description = "É preciso entrar na conta para abrir o arquivo.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden,
        Description = "A conta está inscrita no processo e não pode atuar nele (uniplus.auth.impedido_por_inscricao_no_processo).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
        Description = "A fase, a chamada, o produto, o documento ou o arquivo não existe, ou a conta não pode publicar os documentos da fase (uniplus.selecao.resultado_da_chamada.nao_encontrado) ou não tem as permissões de consultar os dados identificadores e os sensíveis na unidade da fase (uniplus.selecao.processo_seletivo.nao_encontrado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable,
        Description = "A versão pedida do formato da resposta não é aceita.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity,
        Description = "O documento não está pronto (uniplus.selecao.documento_do_resultado.documento_nao_gerado) ou o arquivo não está mais disponível (uniplus.selecao.documento_do_resultado.arquivo_apagado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O acesso ou a leitura não pôde ser registrado (uniplus.autorizacao.registro_de_acesso.falha_ao_gravar), e o endereço não foi entregue.")]
    public async Task<IActionResult> ObterAcesso(Guid processoSeletivoId, Guid faseId, Guid chamadaId, Guid produtoId,
        Guid documentoId, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result<AcessoDocumentoAPublicarDto> resultado = await queryBus.Send(new ObterAcessoAoArquivoDaListaDaChamadaQuery(
            processoSeletivoId, faseId, chamadaId, produtoId, documentoId, arquivoId), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } acesso ? Ok(acesso) : resultado.ToActionResult(mapper);
    }
}
