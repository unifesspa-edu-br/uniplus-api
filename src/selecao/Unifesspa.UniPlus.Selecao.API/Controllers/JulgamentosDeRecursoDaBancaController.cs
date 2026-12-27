namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Os julgamentos de recurso da banca: a consulta, as pessoas que podem receber o recurso, a proposta, o voto, o encerramento, a
/// devolução e a decisão.
/// </summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/bancas/{bancaId:guid}")]
public sealed class JulgamentosDeRecursoDaBancaController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Lista os julgamentos de recurso encaminhados à banca, decididos ou não, ordenados pelo identificador, com o número da
    /// inscrição, o nome de quem recorreu e a análise contestada; cada inscrição exibida fica registrada. O julgamento que foi
    /// encaminhado depois a outra banca sai da lista desta, e o que aguarda o reexame de documento reenviado no recurso não aparece
    /// até o reexame terminar. O filtro por situação vale no instante da primeira página, que as
    /// páginas seguintes mantêm; com <c>include_total=true</c>, o total vem em <c>X-Total-Count</c>.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="page">A página pedida.</param>
    /// <param name="pedido">O filtro da lista e se o total é pedido.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpGet("julgamentos-de-recurso")]
    [EndpointName("ListarJulgamentosDeRecursoDaBanca")]
    [ExigeAtoDaBancaDeRecurso(PermissaoSelecao.RecursosJulgar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "julgamento-de-recurso-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<JulgamentoDeRecursoDaBancaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid faseId, Guid bancaId,
        [FromCursor("julgamentos-de-recurso-da-banca", "processoSeletivoId", "faseId", "bancaId")] PageRequest page,
        [FromQuery] PedidoDosJulgamentos pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(pedido);
        Result<SituacaoDoJulgamento?> situacao = FiltroPedidoDeJulgamentos.Resolver(pedido.Situacao);
        if (situacao.IsFailure) { return situacao.ToActionResult(mapper); }
        PaginaPedida pagina = new(page.AfterSortKey, page.AfterId, page.Limit, page.Direction, pedido.IncluirTotal);
        Result<ListarJulgamentosDeRecursoDaBancaResult> resultado = await queryBus.Send(
            new ListarJulgamentosDeRecursoDaBancaQuery(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), situacao.Value, pagina),
            cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) { return resultado.ToActionResult(mapper); }
        ListarJulgamentosDeRecursoDaBancaResult lista = resultado.Value!;
        return await this.OkPaginatedAsync(lista.Items, lista.Anterior, lista.Proximo, page,
            total: lista.Total, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Consulta um julgamento encaminhado à banca: o número da inscrição, o nome de quem recorreu, a análise contestada, a
    /// proposta, a participação de quem consulta, quantos votos há e faltam na votação, o placar depois de encerrada e os motivos
    /// com que ele pode ser decidido. A inscrição fica registrada. Não diz quem votou nem o voto de outra pessoa.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="julgamentoId">O julgamento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpGet("julgamentos-de-recurso/{julgamentoId:guid}")]
    [EndpointName("ObterJulgamentoDeRecursoDaBanca")]
    [ExigeAtoDaBancaDeRecurso(PermissaoSelecao.RecursosJulgar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "julgamento-de-recurso-para-a-banca", Versions = [1])]
    [ProducesResponseType(typeof(JulgamentoDeRecursoParaABancaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Obter(Guid processoSeletivoId, Guid faseId, Guid bancaId, Guid julgamentoId, CancellationToken cancellationToken)
    {
        Result<JulgamentoDeRecursoParaABancaDto> resultado = await queryBus.Send(
            new ObterJulgamentoDeRecursoDaBancaQuery(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), julgamentoId),
            cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value!.ComCodigosPublicos(mapper)) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Lista quem pode receber agora o recurso: quem está em exercício na banca, não tem inscrição enviada no processo e ainda não
    /// está com ele. Vem a presidência, a vice-presidência e os demais, em ordem alfabética, com a função que cada pessoa exerce.
    /// A lista é vazia onde a banca vota, no julgamento decidido e quando o sistema não sabe aplicar a regra da banca. Cabe a quem
    /// conduz o julgamento, na presidência ou na vice.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="julgamentoId">O julgamento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpGet("julgamentos-de-recurso/{julgamentoId:guid}/pessoas-que-podem-receber")]
    [EndpointName("ListarPessoasQuePodemReceberORecurso")]
    [ExigeAtoDaBancaDeRecurso(PermissaoSelecao.RecursosPresidirJulgamento)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "pessoa-que-pode-receber-o-recurso", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<PessoaQuePodeReceberORecursoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarPessoasQuePodemReceber(
        Guid processoSeletivoId, Guid faseId, Guid bancaId, Guid julgamentoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<PessoaQuePodeReceberORecursoDto>> resultado = await queryBus.Send(
            new ListarPessoasQuePodemReceberORecursoQuery(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), julgamentoId),
            cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Registra a proposta de decisão, que pode informar correções de notas do ENEM em recurso de classificação.
    /// A nova substitui a anterior, cujos votos deixam de valer. Na banca que vota,
    /// cabe a quem conduz o julgamento; onde uma só pessoa decide, a quem está com o recurso.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="julgamentoId">O julgamento.</param>
    /// <param name="request">As notas informadas na proposta, quando houver.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpPost("julgamentos-de-recurso/{julgamentoId:guid}/propostas")]
    [EndpointName("RegistrarPropostaDoJulgamentoDeRecurso")]
    [ExigeConducaoDoJulgamentoDeRecurso]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recibo-da-proposta-do-julgamento", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDaPropostaDoJulgamentoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Propor(Guid processoSeletivoId, Guid faseId, Guid bancaId, Guid julgamentoId,
        [FromBody] RegistrarPropostaDoJulgamentoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<ReciboDaPropostaDoJulgamentoDto> resultado = await commandBus.Send(
            new RegistrarPropostaDoJulgamentoCommand(new(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), julgamentoId),
                request.Notas?.Select(static nota => (nota ?? new(null, null, null, null)).ParaDominio()).ToArray()),
            cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? CreatedAtAction(nameof(Obter), new { processoSeletivoId, faseId, bancaId, julgamentoId }, resultado.Value)
            : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Registra o voto de quem faz o pedido na proposta que ele leu. Votar de novo, com outro sentido, muda o voto enquanto a
    /// votação está aberta. Quando a banca encerra com o voto de todos, o último voto encerra a votação.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="julgamentoId">O julgamento.</param>
    /// <param name="propostaId">A proposta em votação.</param>
    /// <param name="request">O sentido do voto.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpPost("julgamentos-de-recurso/{julgamentoId:guid}/propostas/{propostaId:guid}/votos")]
    [EndpointName("VotarNoJulgamentoDeRecurso")]
    [ExigeAtoDaBancaDeRecurso(PermissaoSelecao.RecursosJulgar)]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recibo-do-voto", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDoVotoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Votar(Guid processoSeletivoId, Guid faseId, Guid bancaId, Guid julgamentoId, Guid propostaId,
        [FromBody] VotarNoJulgamentoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<ReciboDoVotoDto> resultado = await commandBus.Send(
            new VotarNoJulgamentoCommand(new(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), julgamentoId), propostaId, request.Sentido),
            cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? CreatedAtAction(nameof(Obter), new { processoSeletivoId, faseId, bancaId, julgamentoId }, resultado.Value)
            : resultado.ToActionResult(mapper);
    }

    /// <summary>Encerra a votação da proposta e apura o resultado. Cabe a quem conduz o julgamento, na presidência ou na vice.</summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="julgamentoId">O julgamento.</param>
    /// <param name="propostaId">A proposta em votação.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpPost("julgamentos-de-recurso/{julgamentoId:guid}/propostas/{propostaId:guid}/encerramento")]
    [EndpointName("EncerrarVotacaoDoJulgamentoDeRecurso")]
    [ExigeAtoDaBancaDeRecurso(PermissaoSelecao.RecursosPresidirJulgamento)]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recibo-do-encerramento-da-votacao", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDoEncerramentoDaVotacaoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Encerrar(
        Guid processoSeletivoId, Guid faseId, Guid bancaId, Guid julgamentoId, Guid propostaId, CancellationToken cancellationToken)
    {
        Result<ReciboDoEncerramentoDaVotacaoDto> resultado = await commandBus.Send(
            new EncerrarVotacaoDoJulgamentoCommand(new(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), julgamentoId), propostaId),
            cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? CreatedAtAction(nameof(Obter), new { processoSeletivoId, faseId, bancaId, julgamentoId }, resultado.Value)
            : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Devolve a proposta, com a justificativa, para que se registre outra: por defeito visto antes do encerramento da votação, ou
    /// porque a votação foi favorável e a proposta não melhora o resultado. Na banca que vota, cabe a quem conduz o julgamento; onde
    /// uma só pessoa decide, a quem está com o recurso.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="julgamentoId">O julgamento.</param>
    /// <param name="propostaId">A proposta devolvida.</param>
    /// <param name="request">A justificativa.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpPost("julgamentos-de-recurso/{julgamentoId:guid}/propostas/{propostaId:guid}/devolucao")]
    [EndpointName("DevolverPropostaDoJulgamentoDeRecurso")]
    [ExigeConducaoDoJulgamentoDeRecurso]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recibo-da-devolucao-da-proposta", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDaDevolucaoDaPropostaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Devolver(Guid processoSeletivoId, Guid faseId, Guid bancaId, Guid julgamentoId, Guid propostaId,
        [FromBody] DevolverPropostaDoJulgamentoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<ReciboDaDevolucaoDaPropostaDto> resultado = await commandBus.Send(new DevolverPropostaDoJulgamentoCommand(
            new(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), julgamentoId), propostaId, request.Justificativa),
            cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? CreatedAtAction(nameof(Obter), new { processoSeletivoId, faseId, bancaId, julgamentoId }, resultado.Value)
            : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Decide o recurso com um dos motivos do edital e a justificativa, e conclui o julgamento. Na banca que vota, o sentido é o
    /// apurado na votação, e decide quem conduz o julgamento; onde uma só pessoa decide, o sentido é o do motivo, e decide quem
    /// está com o recurso. Na decisão desfavorável, podem ser citados os itens do edital descumpridos. A decisão não muda depois de
    /// registrada.
    /// </summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="faseId">A fase da banca.</param>
    /// <param name="bancaId">A banca que julga o recurso.</param>
    /// <param name="julgamentoId">O julgamento.</param>
    /// <param name="request">A proposta, o motivo, a justificativa e os itens do edital.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    [HttpPost("julgamentos-de-recurso/{julgamentoId:guid}/decisao")]
    [EndpointName("DecidirJulgamentoDeRecurso")]
    [ExigeConducaoDoJulgamentoDeRecurso]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recibo-da-decisao-do-recurso", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDaDecisaoDoRecursoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Decidir(Guid processoSeletivoId, Guid faseId, Guid bancaId, Guid julgamentoId,
        [FromBody] DecidirJulgamentoDeRecursoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<ReciboDaDecisaoDoRecursoDto> resultado = await commandBus.Send(new DecidirJulgamentoDeRecursoCommand(
            new(processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), julgamentoId),
            new(request.PropostaId.GetValueOrDefault(), request.MotivoId, request.Justificativa, request.ItensDoEdital,
                request.Sentido is null ? null : CatalogoDe<SentidoDoMotivo>.TentarObter(request.Sentido, out SentidoDoMotivo sentido)
                    ? sentido : (SentidoDoMotivo)(-1))),
            cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? CreatedAtAction(nameof(Obter), new { processoSeletivoId, faseId, bancaId, julgamentoId }, resultado.Value)
            : resultado.ToActionResult(mapper);
    }
}
