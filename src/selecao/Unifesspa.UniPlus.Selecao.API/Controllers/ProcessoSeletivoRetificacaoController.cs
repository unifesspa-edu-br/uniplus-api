namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using System.Diagnostics.CodeAnalysis;

using Application.DTOs;
using Application.Queries.ProcessosSeletivos;
using Application.Queries.ProcessosSeletivos.Retificacao;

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
/// Retificação do processo já publicado, pelo envio único do documento da configuração.
/// </summary>
[ApiController]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos")]
[Tags("ProcessoSeletivo")]
[Authorize]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "ASP.NET Core ControllerFeatureProvider só descobre controllers public; sem isso o MVC ignora a classe e nenhum endpoint é registrado.")]
public sealed class ProcessoSeletivoRetificacaoController : ControllerBase
{
    private const string DescricaoDoETag = "O ETag da versão que a retificação criou, para o If-Match da próxima retificação.";

    private const string DescricaoDoCorpoAcimaDoLimite =
        "O corpo passa de 2 MiB (uniplus.requisicao.corpo_acima_do_limite), ou o documento passa do limite de profundidade ou de nós do formato "
        + "(uniplus.selecao.documento_da_configuracao.acima_do_limite).";

    private const string DescricaoDasRecusasDoCicloNovo =
        "Todas as causas conferíveis voltam juntas em errors[]. Sobre os ciclos novos: a retificação que exige novo ciclo do resultado preliminar "
        + "e não o declara em ciclosNovos (uniplus.selecao.retificacao.ciclo_novo_nao_declarado, sem campo) e o item declarado sem preliminar "
        + "publicado e com o ciclo aberto, declarado como definitivo ou inexistente na versão publicada, apontado em ciclosNovos[i] "
        + "(uniplus.selecao.retificacao.ciclo_novo_de_item_sem_preliminar_aberto).";

    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;

    public ProcessoSeletivoRetificacaoController(
        ICommandBus commandBus,
        IQueryBus queryBus,
        IDomainErrorMapper mapper)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
    }

    /// <summary>
    /// Retifica o processo já publicado por substituição integral. Envie o documento integral da última exportação, com as partes desejadas,
    /// junto com o motivo, o ato e o edital de retificação. Uma fase ou etapa que faltar no envio é tratada como retirada e recusada; um motivo de decisão que faltar é retirado, quando a avaliação do lugar dele ainda não começou.
    /// O <c>If-Match</c> deve trazer o ETag da versão lida na exportação. A retificação cria uma nova versão e preserva a anterior.
    /// </summary>
    /// <remarks>
    /// São aceitas mudanças de prazos de fases e etapas existentes e a inclusão ou retirada de exigências de documento em fase
    /// não concluída. Também é possível incluir fases e etapas novas, com seus motivos de decisão, incluir motivo de decisão ativo, com justificativa, em fase ou etapa já publicada cuja avaliação ainda não começou, e declarar a manifestação
    /// de interesse quando o processo ainda não a previa. As fases e etapas novas podem aparecer em qualquer posição do
    /// documento enviado, mas entram ao fim das existentes. Uma fase nova deve começar depois do momento do envio; uma etapa
    /// nova só pode entrar em uma fase que ainda não começou ou em uma fase nova.
    /// Omitir uma banca de fase ou etapa que ainda não começou a retira, quando nada depende dela.
    /// Em fase não concluída, é possível incluir formulário ao fim da lista, retirar formulário facultativo, torná-lo obrigatório
    /// e alterar a opção de enviar com o cadastro em análise. São recusadas a retirada de formulário obrigatório, a mudança de
    /// obrigatório para facultativo, a troca de fase, a inclusão fora do fim, a reordenação e as alterações protegidas de formulário
    /// de fase concluída. Continuam recusadas a retirada de fase ou etapa, a mudança de outros campos de partes existentes e a reserva por número da chamada.
    /// As permissões de configurar e de publicar o processo e o <c>If-Match</c> são conferidos antes de o corpo ser lido. Sem <c>If-Match</c> a resposta é 428; se a versão atual do processo já
    /// não é a lida, 412. A recusa não grava nada, e todas as causas conferíveis voltam juntas em <c>errors[]</c>, com o ponteiro no
    /// documento (por exemplo <c>/cronograma/fases/1/fim</c>) nas que apontam o documento. O alvo da retificação não é informado
    /// pelo cliente: o servidor o identifica pela versão atual. Repetir o envio com a mesma
    /// <c>Idempotency-Key</c> e o mesmo corpo devolve a resposta guardada, sem segunda versão.
    /// </remarks>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosPublicar)]
    [HttpPost("{id:guid}/retificacoes")]
    [EndpointName("RetificarProcessoSeletivo")]
    [ExigeOIfMatchDaRetificacao]
    [RequiresIdempotencyKey]
    [PrecondicaoObrigatoria]
    [RequestSizeLimit(LimitesDoDocumento.TamanhoMaximoEmBytes)]
    [EmiteETag(Descricao = DescricaoDoETag)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict,
        Description = "Responde 409 quando outra publicação ou retificação concorrente congelou uma versão da configuração entre a leitura e a gravação desta (reler o processo e enviar novamente), quando o identificador legível já é de outro certame (uniplus.selecao.processo_seletivo.identificador_legivel_em_uso), o objeto já tem ato vivo do tipo (uniplus.publicacoes.ato_normativo.objeto_ja_tem_ato_vivo_do_tipo), o ato que se corrige já foi retificado (uniplus.publicacoes.ato_normativo.ato_ja_retificado) e quando outra requisição com a mesma Idempotency-Key ainda está em processamento.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge,
        Description = DescricaoDoCorpoAcimaDoLimite)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity,
        Description = DescricaoDasRecusasDoCicloNovo)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> Retificar(
        Guid id,
        [FromBody] RetificarProcessoSeletivoRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // O filtro já recusou o If-Match ausente ou malformado; aqui só se lê o valor que ele aceitou.
        PrecondicaoIfMatch precondicao = PrecondicaoDaRetificacao.Exigir(ifMatch).Value!;

        Result<string> resultado = await _commandBus
            .Send(request.ParaComando(id, precondicao), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? RetificadoComETag(resultado.Value!) : await RecusaAsync(request, resultado, id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Analisa o documento da retificação sem gravar alterações.</summary>
    /// <remarks>
    /// A ausência de pendências significa que o documento, o período de inscrição, o tipo do ato e, quando o pedido informa
    /// o bloco edital, os anexos passaram pela conferência. O número e o documento do edital e os demais dados do ato são
    /// conferidos só no envio. A análise não garante a aceitação do envio, pois as condições são conferidas novamente nesse
    /// momento. Os avisos, quando vêm, não impedem o envio; cada um avisa que uma fase ficou sem assinantes.
    /// </remarks>
    [ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosConfigurar)]
    [HttpPost("{id:guid}/retificacoes/analise")]
    [EndpointName("AnalisarRetificacao")]
    [ExigeOIfMatchDaRetificacao]
    [PrecondicaoObrigatoria]
    [RequestSizeLimit(LimitesDoDocumento.TamanhoMaximoEmBytes)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "analise-da-retificacao", Versions = [1])]
    [ProducesResponseType(typeof(AnaliseDaRetificacaoResponse), StatusCodes.Status200OK, Description = "A análise foi concluída. Confira as alterações e as pendências encontradas.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, Description = "Não foi possível entender qual versão do processo está sendo vista. Recarregue a página e tente de novo.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized, Description = "É preciso entrar na conta para analisar a retificação.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, Description = "Quem está inscrito neste processo não pode atuar nele. Peça a outra pessoa da equipe.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, Description = "O processo não foi encontrado, ou a pessoa não tem permissão nele.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable, Description = "A versão pedida do formato da resposta não é aceita.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed, Description = "Outra pessoa alterou o processo depois que ele foi aberto. Exporte de novo a versão atual e refaça a retificação.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge, Description = "O documento enviado é maior que o limite aceito.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity, Description = "O processo precisa estar publicado para ser retificado.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired, Description = "Falta informar qual versão do processo está sendo vista. Exporte de novo a versão atual e tente de novo.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable, Description = "Não foi possível conferir os municípios e endereços, os assinantes ou registrar a consulta agora. Tente de novo em alguns minutos.")]
    public async Task<IActionResult> Analisar(
        Guid id, [FromBody] AnalisarRetificacaoRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PrecondicaoIfMatch precondicao = PrecondicaoDaRetificacao.Exigir(ifMatch).Value!;
        Result<AnaliseDaRetificacaoDto> resultado = await _queryBus
            .Send(request.ParaConsulta(id, precondicao), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? Ok(new AnaliseDaRetificacaoResponse(resultado.Value!.PartesAlteradas, [.. resultado.Value.Errors.Select(erro => ItemDeErroDeCampo.De(erro, _mapper))])
            { DeclaracoesMantidasAusentes = resultado.Value.DeclaracoesMantidasAusentes, Avisos = resultado.Value.Avisos, AssinantesDasFases = resultado.Value.AssinantesDasFases })
            : resultado.ToActionResult(_mapper);
    }

    private NoContentResult RetificadoComETag(string etag)
    {
        Response.Headers.ETag = etag;
        return NoContent();
    }

    private async Task<IActionResult> RecusaAsync(
        RetificarProcessoSeletivoRequest request, Result<string> resultado, Guid id, CancellationToken cancellationToken) =>
        await EnriquecimentoDaPublicacao.EnriquecerComObrigatoriedadesReprovadasAsync(
            _queryBus, Result.ValidationFailure(resultado.Errors), resultado.ToActionResult(_mapper), id, request.PeriodoInscricaoInicio, cancellationToken)
            .ConfigureAwait(false);
}
