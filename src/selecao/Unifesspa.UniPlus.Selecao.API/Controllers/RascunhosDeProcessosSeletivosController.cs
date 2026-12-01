namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.Commands.Rascunhos;
using Application.DTOs;
using Application.Queries.Rascunhos;

using Contracts.Requests;
using Contracts.Responses;

using Http;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O rascunho do processo seletivo: o documento da configuração antes da primeira publicação. O corpo de criação e de
/// substituição é o próprio documento JSON, no formato de <c>contracts/selecao/configuracao/v1</c>, de até 2 MiB; a
/// exportação devolve o mesmo documento. Cada revisão do rascunho tem um <c>ETag</c>, e a substituição e a exclusão exigem
/// o <c>If-Match</c> da revisão que a pessoa leu.
/// </summary>
[ApiController]
[Route("rascunhos-de-processos-seletivos")]
[Tags("RascunhoDeProcessoSeletivo")]
[Authorize]
public sealed class RascunhosDeProcessosSeletivosController : ControllerBase
{
    private const string DescricaoDoETag = "A revisão do rascunho que a resposta descreve, para o If-Match da próxima substituição ou exclusão.";

    private const string DescricaoDaExportacao =
        "Exporta o documento do rascunho. Traz o id do rascunho na raiz e, ao lado dos códigos, os descritivos só de leitura que o Uni+ "
        + "já guarda nos cadastros. Em cada distribuição de vagas, traz o quadro de vagas por modalidade e o total de vagas do edital, "
        + "calculados dos cadastros no momento da exportação; a distribuição que não puder ser calculada permanece no documento sem esses dois campos. O descritivo cujo cadastro "
        + "não resolve também é omitido. Não traz versao nem publicadoEm, que não existem antes da publicação.";

    /// <summary>O cabeçalho com a revisão do rascunho em que o painel e a conformidade legal foram calculados.</summary>
    public const string CabecalhoDaRevisaoDoRascunho = "X-Revisao-Do-Rascunho";

    private const string DescricaoDaRevisaoDoRascunho =
        "A revisão do rascunho em que a resposta foi calculada, a mesma que o ETag da exportação do documento informa. Não há ETag: o resultado "
        + "muda também quando um cadastro citado muda, e por isso a resposta nunca é guardada (Cache-Control: no-store).";

    private const string DescricaoDoCorpoAcimaDoLimite =
        "O corpo passa de 2 MiB (uniplus.requisicao.corpo_acima_do_limite), ou o documento passa do limite de profundidade ou de nós do formato "
        + "(uniplus.selecao.documento_da_configuracao.acima_do_limite).";

    private const string DescricaoDaSubstituicao =
        "Substitui o documento inteiro do rascunho. O corpo é o documento completo: todo bloco que o corpo não traz é apagado, e nada é "
        + "mesclado com o que estava salvo. Uma lista enviada como [] continua presente e declara nenhum item; só o bloco omitido é "
        + "apagado. Para mudar uma parte, leia o rascunho pelo GET, altere a parte e envie o documento inteiro. Devolva a chave de cada "
        + "parte que o esquema identifica por chave, como a leitura a trouxe, porque as referências entre as partes (decisões, dados, "
        + "produtos) usam a chave; essa parte, sem a chave, recusa o salvamento (422). A distribuição de vagas é identificada por "
        + "ofertaCursoCodigo e não tem chave. O id da raiz e os campos somente de leitura enviados são ignorados: vale o rascunho da "
        + "rota. Exige o If-Match da revisão lida. Se outra operação no mesmo rascunho ainda não tiver terminado e a espera passar do "
        + "limite, a resposta é 503, nada é gravado e o envio pode ser repetido.";

    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;

    public RascunhosDeProcessosSeletivosController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
    }

    /// <summary>
    /// Cria um rascunho a partir do documento da configuração, digitado pela tela ou importado de um arquivo. O documento
    /// precisa respeitar o formato e nomear em <c>identificacao.unidadeAdministradoraCodigo</c> uma unidade em que a pessoa
    /// configura processos. O rascunho nasce na revisão 1 e o <c>id</c> devolvido será o do processo na publicação.
    /// </summary>
    /// <remarks>
    /// O <c>id</c>, a <c>versao</c> e o <c>publicadoEm</c> da raiz e todo campo marcado <c>readOnly</c> no esquema são
    /// ignorados. Toda parte que o esquema exige com <c>chave</c> a traz: a chave é escolhida por quem cria a parte, e o
    /// sistema não a atribui. A parte sem <c>chave</c> recusa o salvamento (422), no ponteiro da chave que falta. O
    /// diagnóstico aponta modelos citados que não foram enviados ao rascunho ou ainda não foram confirmados, as recusas do
    /// cadastro de reserva (no ponteiro do item e do campo recusado) e da manifestação de interesse, e as da prova presencial: a
    /// declaração que falta, o processo sem município, cada município com a UF diferente da do código, repetido ou que o Geo não
    /// conhece, e a lista acima do limite. Nada disso impede o salvamento: a recusa (422) vem na publicação. O código do IBGE fora do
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
        return CreatedAtAction(nameof(Obter), new { id = resultado.Value.Id }, RascunhoCriadoResponse.De(resultado.Value, _mapper));
    }

    /// <summary>
    /// Exporta o documento do rascunho. Traz o <c>id</c> do rascunho na raiz e, ao lado dos códigos de identificação, os
    /// descritivos só de leitura que o Uni+ já guarda nos cadastros: nomes das unidades, dos tipos, das categorias, das ofertas
    /// de curso, das modalidades, do atendimento e da base legal da FADA, o nome e a UF da localidade, o nome de cada município de
    /// prova no Geo (omitido se o Geo não responde ou se há mais municípios distintos que o limite), o quadro de pesos por área do
    /// Enem da resolução citada na classificação e o rótulo de cada valor de código e da participação da reserva de cada chamada.
    /// O descritivo cujo cadastro não resolve é omitido. Não traz <c>versao</c> nem <c>publicadoEm</c>, que não existem
    /// antes da publicação. Em cada distribuição de vagas traz o quadro por modalidade e o total de vagas do edital, calculados
    /// dos cadastros vivos no momento da exportação; a distribuição que não pode ser calculada permanece no documento sem esses dois campos. O <c>ETag</c> da resposta
    /// identifica a revisão exportada.
    /// </summary>
    [HttpGet("{id:guid}")]
    [EndpointName("ObterRascunhoDeProcessoSeletivo")]
    [EndpointSummary("Exporta o documento do rascunho")]
    [EndpointDescription(DescricaoDaExportacao)]
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [VendorMediaType(Resource = "rascunho-de-processo-seletivo", Versions = [1])]
    [RespostaJson(EsquemaPublicadoDoDocumento.Componente)]
    [EmiteETag(Descricao = DescricaoDoETag)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken)
    {
        Result<RascunhoExportadoDto> resultado = await _queryBus
            .Send(new ObterRascunhoDeProcessoSeletivoQuery(id), cancellationToken)
            .ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }

        Response.Headers.ETag = resultado.Value!.ETag;
        return Ok(resultado.Value.Documento);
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
        Description = "O rascunho já foi publicado e virou o processo seletivo de mesmo identificador (uniplus.selecao.rascunho_de_processo_seletivo.ja_publicado).")]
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
    /// o publicado responde 409.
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
        Description = "O rascunho já foi publicado e virou o processo seletivo de mesmo identificador (uniplus.selecao.rascunho_de_processo_seletivo.ja_publicado).")]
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
        Description = "O rascunho já virou processo (uniplus.selecao.rascunho_de_processo_seletivo.ja_publicado), o identificador legível já é de outro certame (uniplus.selecao.processo_seletivo.identificador_legivel_em_uso), o objeto já tem ato vivo do tipo ou outra requisição com a mesma Idempotency-Key ainda está em processamento.")]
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

    /// <summary>
    /// O painel de conformidade do rascunho, calculado sobre o documento dele pela mesma leitura, a mesma formação do processo e a
    /// mesma conferência da publicação. Mostra as mesmas pendências que a publicação recusaria, inclusive as da identificação (nome,
    /// tipo de processo, unidade administradora e origem dos candidatos) e cada parte do documento que a leitura recusou. Não grava
    /// nada e não muda a revisão do rascunho.
    /// </summary>
    /// <remarks>
    /// Sem <c>ETag</c>: o painel muda também quando um cadastro citado muda, sem que a revisão mude. O cabeçalho
    /// <c>X-Revisao-Do-Rascunho</c> informa a revisão em que ele foi calculado, e a resposta nunca é guardada.
    /// </remarks>
    [HttpGet("{id:guid}/conformidade")]
    [EndpointName("VerificarConformidadeDoRascunho")]
    [EndpointSummary("Painel de conformidade do rascunho")]
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [VendorMediaType(Resource = "conformidade-processo-seletivo", Versions = [1])]
    [EmiteHeader(CabecalhoDaRevisaoDoRascunho, DescricaoDaRevisaoDoRascunho)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(ConformidadeProcessoSeletivoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
        Description = "O rascunho não existe, já virou processo ou a pessoa não configura processos na unidade dele; a resposta é a mesma nos três casos.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O Geo não respondeu e a localidade ou os municípios de prova não puderam ser conferidos.")]
    public async Task<IActionResult> ObterConformidade(Guid id, CancellationToken cancellationToken)
    {
        Result<RespostaComRevisaoDoRascunho<ConformidadeProcessoSeletivoDto>> resultado = await _queryBus
            .Send(new ObterConformidadeDoRascunhoQuery(id), cancellationToken)
            .ConfigureAwait(false);

        return ComRevisaoDoRascunho(resultado);
    }

    /// <summary>
    /// A conformidade legal do rascunho: as obrigatoriedades legais vigentes para o tipo de processo do documento, avaliadas sobre ele
    /// pelo mesmo caminho da consulta do processo gravado. A data de referência é opcional; sem ela, vale o dia que a publicação usaria.
    /// </summary>
    /// <remarks>
    /// A identificação incompleta não impede a resposta quando o tipo de processo está declarado. Sem tipo de processo, ou com um tipo
    /// que o cadastro não conhece, a resposta é 422 com essa causa, somada à do dia de referência que não se deriva. Sem <c>ETag</c> e com
    /// <c>X-Revisao-Do-Rascunho</c>, como o painel de conformidade.
    /// </remarks>
    [HttpGet("{id:guid}/conformidade-legal")]
    [EndpointName("VerificarConformidadeLegalDoRascunho")]
    [EndpointSummary("Conformidade legal do rascunho")]
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [VendorMediaType(Resource = "conformidade-legal-processo-seletivo", Versions = [1])]
    [EmiteHeader(CabecalhoDaRevisaoDoRascunho, DescricaoDaRevisaoDoRascunho)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(ConformidadeLegalProcessoSeletivoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound,
        Description = "O rascunho não existe, já virou processo ou a pessoa não configura processos na unidade dele; a resposta é a mesma nos três casos.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O Geo não respondeu e a localidade ou os municípios de prova não puderam ser conferidos.")]
    public async Task<IActionResult> ObterConformidadeLegal(
        Guid id, [FromQuery] DateOnly? dataReferencia, CancellationToken cancellationToken)
    {
        Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>> resultado = await _queryBus
            .Send(new ObterConformidadeLegalDoRascunhoQuery(id, dataReferencia), cancellationToken)
            .ConfigureAwait(false);

        return ComRevisaoDoRascunho(resultado);
    }

    private IActionResult ComRevisaoDoRascunho<T>(Result<RespostaComRevisaoDoRascunho<T>> resultado)
    {
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }

        Response.Headers[CabecalhoDaRevisaoDoRascunho] = resultado.Value!.Revisao;
        return Ok(resultado.Value.Corpo);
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
