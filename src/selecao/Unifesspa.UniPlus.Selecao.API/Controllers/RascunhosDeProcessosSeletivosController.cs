namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.Commands.Rascunhos;
using Application.DTOs;

using Contracts.Requests;
using Contracts.Responses;

using Http;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Grava, exclui e publica rascunhos de processos seletivos. O corpo de criação e de substituição é o próprio
/// documento JSON, no formato de <c>contracts/selecao/configuracao/v1</c>, de até 2 MiB. A substituição e a exclusão
/// exigem o <c>If-Match</c> da revisão que a pessoa leu.
/// </summary>
[ApiController]
[Route("rascunhos-de-processos-seletivos")]
[Tags("RascunhoDeProcessoSeletivo")]
[Authorize]
public sealed class RascunhosDeProcessosSeletivosController : ControllerBase
{
    internal const string DescricaoDoETag = "A revisão do rascunho que a resposta descreve, para o If-Match da próxima substituição ou exclusão.";

    private const string DescricaoDoCorpoAcimaDoLimite =
        "O corpo passa de 2 MiB (uniplus.requisicao.corpo_acima_do_limite), ou o documento passa do limite de profundidade ou de nós do formato "
        + "(uniplus.selecao.documento_da_configuracao.acima_do_limite).";

    private const string DescricaoDaSubstituicao =
        "Substitui o documento inteiro do rascunho. O corpo é o documento completo: todo bloco que o corpo não traz é apagado, e nada é "
        + "mesclado com o que estava salvo. Uma lista vazia equivale à ausência quando a regra da lista assim determina; o bloco omitido é "
        + "apagado. Para mudar uma parte, leia o rascunho pelo GET, altere a parte e envie o documento inteiro. Devolva a chave de cada "
        + "parte que o esquema identifica por chave, como a leitura a trouxe, porque as referências entre as partes (decisões, dados, "
        + "produtos) usam a chave; essa parte, sem a chave, recusa o salvamento (422). A distribuição de vagas é identificada por "
        + "ofertaCursoCodigo e não tem chave. O id da raiz e os campos somente de leitura enviados são ignorados: vale o rascunho da "
        + "rota. Exige o If-Match da revisão lida. Se outra operação no mesmo rascunho ainda não tiver terminado e a espera passar do "
        + "limite, a resposta é 503, nada é gravado e o envio pode ser repetido. "
        + "Devolva a lista integral de assinantes de cada fase e permiteEnviarComOCadastroEmAnalise de cada formulário para preservá-los; a omissão os retira.";

    private readonly ICommandBus _commandBus;
    private readonly IDomainErrorMapper _mapper;

    public RascunhosDeProcessosSeletivosController(ICommandBus commandBus, IDomainErrorMapper mapper)
    {
        _commandBus = commandBus;
        _mapper = mapper;
    }

    /// <summary>
    /// Cria um rascunho a partir do documento da configuração, digitado pela tela ou importado de um arquivo. O documento
    /// precisa respeitar o formato e nomear em <c>identificacao.unidadeAdministradoraCodigo</c> uma unidade em que a pessoa
    /// configura processos. O rascunho nasce na revisão 1 e o <c>id</c> devolvido será o do processo no cadastro ou na publicação.
    /// </summary>
    /// <remarks>
    /// O <c>id</c>, a <c>versao</c> e o <c>publicadoEm</c> da raiz e todo campo marcado <c>readOnly</c> no esquema são
    /// ignorados. Toda parte que o esquema exige com <c>chave</c> a traz: a chave é escolhida por quem cria a parte, e o
    /// sistema não a atribui. A parte sem <c>chave</c> recusa o salvamento (422), no ponteiro da chave que falta. O
    /// diagnóstico aponta as recusas do cadastro de reserva (no ponteiro do item e do campo recusado) e da manifestação de interesse, e as da prova presencial: a
    /// declaração que falta, o processo sem município, cada município com a UF diferente da do código, repetido ou que o Geo não
    /// conhece, e a lista acima do limite. Nada disso impede o salvamento: as recusas das declarações vêm no cadastro ou na publicação, e as da prova presencial, na publicação. O código do IBGE fora do
    /// formato (sete dígitos com o prefixo de uma UF) é forma do documento: recusa o salvamento (422), sem consultar o Geo. Com o Geo fora do ar, o rascunho é salvo e o
    /// diagnóstico traz um só aviso de Geo indisponível no campo dos municípios, sem aviso por município.
    /// <para>
    /// A resposta não devolve o documento salvo. Os campos somente de leitura da revisão salva obtêm-se relendo a revisão por
    /// <c>GET /rascunhos-de-processos-seletivos/{id}</c> (o <c>Location</c> da resposta). Se o <c>ETag</c> do GET for o
    /// recebido no salvar, a releitura é a revisão salva e o cliente pode copiar dela, pelo ponteiro, os campos somente de
    /// leitura. O <c>ETag</c> confere só a revisão guardada no servidor, não o que foi digitado depois do envio: um campo
    /// descritivo (o nome e a sigla da unidade, o nome do tipo de processo) só é copiado se o campo de código que o define
    /// (<c>unidadeAdministradoraCodigo</c>, <c>tipoProcessoCodigo</c>) continua o mesmo da tela; se foi alterado, o
    /// descritivo da releitura é de outro código e não vale. Se o <c>ETag</c> for diferente, outra pessoa salvou, e o próximo
    /// PUT com o <c>If-Match</c> antigo recebe 412.
    /// </para>
    /// </remarks>
    [HttpPost]
    [EndpointName("CriarRascunhoDeProcessoSeletivo")]
    [RequiresIdempotencyKey]
    [RequestSizeLimit(LimitesDoDocumento.TamanhoMaximoEmBytes)]
    [Consumes("application/json")]
    [CorpoJson(EsquemaPublicadoDoDocumento.Componente)]
    [EmiteETag(Descricao = DescricaoDoETag)]
    [EmiteHeader("Location", "Endereço do rascunho criado.", Status = "201")]
    [ProducesResponseType(typeof(RascunhoCriadoResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden,
        Description = "A pessoa não configura processos na unidade do documento, ou o código não resolve para uma unidade (uniplus.selecao.rascunho_de_processo_seletivo.unidade_fora_da_permissao).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge,
        Description = DescricaoDoCorpoAcimaDoLimite)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Criar(CancellationToken cancellationToken)
    {
        Result<RascunhoSalvoDto> resultado = await EnviarDocumentoAsync(
            documento => new CriarRascunhoDeProcessoSeletivoCommand(documento), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }

        Response.Headers.ETag = resultado.Value!.ETag;
        return CreatedAtAction(nameof(RascunhosDeProcessosSeletivosConsultaController.Obter), RascunhosDeProcessosSeletivosConsultaController.NomeDoController, new { id = resultado.Value.Id }, RascunhoCriadoResponse.De(resultado.Value, _mapper));
    }

    /// <summary>
    /// Substitui o documento inteiro do rascunho, na revisão que a pessoa leu (<c>If-Match</c>). O corpo é o documento
    /// completo: o bloco omitido é apagado, e o que o documento anterior tinha não é mesclado.
    /// </summary>
    /// <remarks>
    /// Os campos <c>readOnly</c> enviados e o <c>id</c> da raiz são ignorados: vale o rascunho da rota. Toda parte que o
    /// esquema exige com <c>chave</c> a traz; a parte sem <c>chave</c> recusa o salvamento (422), no ponteiro da chave que
    /// falta. Para conservar as referências entre partes do documento (decisões, dados, publicações previstas), o cliente devolve a
    /// <c>chave</c> de cada parte como a exportação a trouxe; a chave é escolhida por quem cria a parte e não muda ao
    /// renomear nem ao reordenar, e a referência a uma chave que não existe mais vira diagnóstico, assim como o município de prova
    /// que o Geo não conhece, e as demais recusas da prova presencial listadas no POST. A forma inválida recusa o
    /// documento inteiro sem substituir o anterior. A unidade administradora pode
    /// mudar: a pessoa precisa configurar processos na unidade nova, além da atual. Sem <c>Idempotency-Key</c>: a
    /// substituição integral com precondição já é idempotente. A espera pela trava da linha, quando outra operação a segura,
    /// responde 503.
    /// <para>
    /// A resposta não devolve o documento salvo. Os campos somente de leitura da revisão salva obtêm-se relendo a revisão
    /// por <c>GET /rascunhos-de-processos-seletivos/{id}</c>. Se o <c>ETag</c> do GET for o recebido no salvar, a releitura é
    /// a revisão salva e o cliente pode copiar dela, pelo ponteiro, os campos somente de leitura. O <c>ETag</c> confere só a
    /// revisão guardada no servidor, não o que foi digitado depois do envio: um campo descritivo (o nome e a sigla da
    /// unidade, o nome do tipo de processo) só é copiado se o campo de código que o define
    /// (<c>unidadeAdministradoraCodigo</c>, <c>tipoProcessoCodigo</c>) continua o mesmo da tela; se foi alterado, o
    /// descritivo da releitura é de outro código e não vale. Se o <c>ETag</c> for diferente, outra pessoa salvou, e o próximo
    /// PUT com o <c>If-Match</c> antigo recebe 412.
    /// </para>
    /// </remarks>
    [HttpPut("{id:guid}")]
    [EndpointName("SubstituirRascunhoDeProcessoSeletivo")]
    [EndpointSummary("Substitui o documento inteiro do rascunho")]
    [EndpointDescription(DescricaoDaSubstituicao)]
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [RequestSizeLimit(LimitesDoDocumento.TamanhoMaximoEmBytes)]
    [Consumes("application/json")]
    [CorpoJson(EsquemaPublicadoDoDocumento.Componente)]
    [PrecondicaoObrigatoria]
    [EmiteETag(Descricao = DescricaoDoETag)]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(RascunhoSubstituidoResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
        Description = "O rascunho já virou processo de mesmo identificador, publicado (uniplus.selecao.rascunho_de_processo_seletivo.ja_publicado) ou em rascunho (uniplus.selecao.rascunho_de_processo_seletivo.ja_cadastrado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge,
        Description = DescricaoDoCorpoAcimaDoLimite)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> Substituir(
        Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        Result<PrecondicaoIfMatch> precondicao = PrecondicaoDoRascunho.Exigir(ifMatch);
        Result<RascunhoSalvoDto> resultado = precondicao.IsFailure
            ? Result<RascunhoSalvoDto>.ValidationFailure(precondicao.Errors)
            : await EnviarDocumentoAsync(
                documento => new SubstituirRascunhoDeProcessoSeletivoCommand(id, documento, precondicao.Value!), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }

        Response.Headers.ETag = resultado.Value!.ETag;
        return Ok(RascunhoSubstituidoResponse.De(resultado.Value, _mapper));
    }

    /// <summary>
    /// Exclui o rascunho, na revisão que a pessoa leu (<c>If-Match</c>). Só o rascunho que ainda não virou processo se exclui:
    /// o processo já cadastrado ou publicado responde 409.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [EndpointName("ExcluirRascunhoDeProcessoSeletivo")]
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [PrecondicaoObrigatoria]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
        Description = "O rascunho já virou processo de mesmo identificador, publicado (uniplus.selecao.rascunho_de_processo_seletivo.ja_publicado) ou em rascunho (uniplus.selecao.rascunho_de_processo_seletivo.ja_cadastrado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> Excluir(
        Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        Result<PrecondicaoIfMatch> precondicao = IfMatchHeader.Analisar(ifMatch);
        if (precondicao.IsFailure)
        {
            return precondicao.ToActionResult(_mapper);
        }

        Result resultado = await _commandBus
            .Send(new ExcluirRascunhoDeProcessoSeletivoCommand(id, precondicao.Value!), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>Cadastra o processo em rascunho a partir do documento, sem publicá-lo.</summary>
    /// <remarks>
    /// Exige a revisão lida e uma chave de idempotência. A identificação mínima e as declarações são conferidas;
    /// as pendências de completude ficam para a publicação. O 422 aponta cada recusa no documento.
    /// O rascunho é removido na mesma transação e o processo conserva seu identificador e documentos.
    /// </remarks>
    [HttpPost("{id:guid}/cadastro")]
    [EndpointName("CadastrarProcessoDoRascunho")]
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [RequiresIdempotencyKey]
    [PrecondicaoObrigatoria]
    [EmiteEsperaEsgotadaPelaTrava]
    [EmiteHeader("Location", "Endereço do processo criado.", Status = "201")]
    [ProducesResponseType(typeof(ProcessoCadastradoDoRascunhoResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
        Description = "O rascunho já virou processo publicado (uniplus.selecao.rascunho_de_processo_seletivo.ja_publicado) ou em rascunho (uniplus.selecao.rascunho_de_processo_seletivo.ja_cadastrado), o identificador legível está em uso ou há conflito de idempotência.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> Cadastrar(
        Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        Result<PrecondicaoIfMatch> precondicao = PrecondicaoDoRascunho.Exigir(ifMatch);
        Result resultado = precondicao.IsFailure
            ? Result.ValidationFailure(precondicao.Errors)
            : await _commandBus.Send(new CadastrarProcessoDoRascunhoCommand(id, precondicao.Value!), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? CreatedAtAction(nameof(ProcessoSeletivoController.ObterPorId), "ProcessoSeletivo", new { id }, new ProcessoCadastradoDoRascunhoResponse(id))
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Publica o rascunho: o processo nasce com o identificador do rascunho e a configuração do documento dele, a versão 1 é
    /// congelada e o rascunho é consumido, tudo na mesma transação. O documento da configuração não vem no corpo: é o do rascunho,
    /// lido sob a trava da linha. Exige o <c>If-Match</c> da revisão que a pessoa viu e a chave de idempotência.
    /// </summary>
    /// <remarks>
    /// O 422 traz uma causa por problema, no ponteiro da posição enviada no documento, e não traz as pendências do checklist.
    /// A repetição de uma publicação que já criou o processo responde 409 (<c>ja_publicado</c>), mesmo depois de a chave de
    /// idempotência expirar. A recusa não grava nada, e o rascunho continua na mesma revisão.
    /// </remarks>
    [HttpPost("{id:guid}/publicacao")]
    [EndpointName("PublicarRascunhoDeProcessoSeletivo")]
    [EndpointSummary("Publica o rascunho e cria o processo seletivo")]
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosPublicar)]
    [RequiresIdempotencyKey]
    [PrecondicaoObrigatoria]
    [EmiteEsperaEsgotadaPelaTrava]
    [EmiteHeader("Location", "Endereço do processo criado.", Status = "201")]
    [ProducesResponseType(typeof(RascunhoPublicadoResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
        Description = "O rascunho já virou processo (uniplus.selecao.rascunho_de_processo_seletivo.ja_publicado ou uniplus.selecao.rascunho_de_processo_seletivo.ja_cadastrado), o identificador legível já é de outro certame (uniplus.selecao.processo_seletivo.identificador_legivel_em_uso), o objeto já tem ato vivo do tipo ou outra requisição com a mesma Idempotency-Key ainda está em processamento.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> Publicar(
        Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, [FromBody] PublicarProcessoSeletivoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<PrecondicaoIfMatch> precondicao = PrecondicaoDoRascunho.Exigir(ifMatch);
        Result resultado = precondicao.IsFailure
            ? Result.ValidationFailure(precondicao.Errors)
            : await _commandBus.Send(request.ParaPublicarRascunho(id, precondicao.Value!), cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess
            ? CreatedAtAction(nameof(ProcessoSeletivoController.ObterPorId), "ProcessoSeletivo", new { id }, new RascunhoPublicadoResponse(id))
            : resultado.ToActionResult(_mapper);
    }

    // O corpo é lido aqui, na borda, e só o texto do documento atravessa para o comando.
    private async Task<Result<RascunhoSalvoDto>> EnviarDocumentoAsync(
        Func<string, ICommand<Result<RascunhoSalvoDto>>> comando, CancellationToken cancellationToken)
    {
        Result<string> documento = await CorpoDoDocumento.LerAsync(Request.Body, cancellationToken).ConfigureAwait(false);
        return documento.IsFailure
            ? Result<RascunhoSalvoDto>.ValidationFailure(documento.Errors)
            : await _commandBus.Send(comando(documento.Value!), cancellationToken).ConfigureAwait(false);
    }
}
