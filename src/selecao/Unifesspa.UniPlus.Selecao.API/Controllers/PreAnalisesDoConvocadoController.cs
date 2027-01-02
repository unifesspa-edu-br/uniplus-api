namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As pré-análises da pessoa convocada num cadastro, para quem conduz a banca de análise.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/etapas/{etapaId:guid}/bancas/{bancaId:guid}/avaliacoes/{avaliacaoId:guid}/pre-analises")]
public sealed class PreAnalisesDoConvocadoController(IQueryBus queryBus, ICommandBus commandBus, IDomainErrorMapper mapper)
    : ControllerBase
{
    /// <summary>Lista as pré-análises da pessoa convocada, com o que impede devolver cada uma.</summary>
    /// <remarks>
    /// Traz todos os formulários que cada pré-análise confere, com o prazo de cada um. Não traz o que foi conferido, o que foi pedido
    /// nem quem pré-analisou.
    /// </remarks>
    [HttpGet]
    [EndpointName("ListarPreAnalisesDoConvocado")]
    [ExigeAtoDaBancaQueAnalisaCadastros(PermissaoSelecao.AvaliacoesConduzir)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "pre-analise-do-convocado", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<PreAnaliseDoConvocadoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Listar([FromRoute] RotaDoCadastroDaBanca rota, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        Result<IReadOnlyList<PreAnaliseDoConvocadoDto>> lista = await queryBus.Send(new ListarPreAnalisesDoConvocadoQuery(
            rota.ProcessoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), rota.AvaliacaoId), cancellationToken).ConfigureAwait(false);
        return lista.IsSuccess
            ? Ok(lista.Value!.Select(preAnalise => preAnalise.ComCodigosPublicos(mapper)).ToArray())
            : lista.ToActionResult(mapper);
    }

    /// <summary>Devolve a quem a fez uma pré-análise concluída.</summary>
    /// <remarks>
    /// Exige o <c>If-Match</c> com o <c>eTag</c> da consulta: se a pré-análise mudou depois, a devolução é recusada. Só é aceita com o
    /// prazo de envio de ao menos um formulário conferido aberto e antes do resultado da banca de análise. Quem pré-analisou volta a ter
    /// o cadastro em aberto, com o que tinha marcado, e vê a justificativa até concluir de novo.
    /// </remarks>
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost("{preAnaliseId:guid}/devolucoes")]
    [EndpointName("DevolverPreAnaliseDoConvocado")]
    [ExigeAtoDaBancaQueAnalisaCadastros(PermissaoSelecao.AvaliacoesConduzir)]
    [ExigeOIfMatchDaAvaliacao]
    [PrecondicaoObrigatoria]
    [RequiresIdempotencyKey]
    [EmiteETag(Descricao = "Versão nova da pré-análise, depois da devolução.")]
    [VendorMediaType(Resource = "devolucao-da-pre-analise", Versions = [1])]
    [ProducesResponseType(typeof(PreAnaliseDevolvidaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Devolver([FromRoute] RotaDaPreAnaliseDoConvocado rota,
        [FromBody] DevolverPreAnaliseRequest request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        ArgumentNullException.ThrowIfNull(request);
        // O filtro já recusou o If-Match ausente ou malformado; aqui só se lê o valor que ele aceitou.
        PrecondicaoIfMatch precondicao = PrecondicaoDaAvaliacao.Exigir(ifMatch).Value!;
        Result<PreAnaliseDevolvidaDto> devolvida = await commandBus.Send(new DevolverPreAnaliseCommand(rota.ProcessoSeletivoId,
            AtoDaBancaNaRequisicao.Ato(HttpContext), rota.AvaliacaoId, rota.PreAnaliseId, precondicao, request.Justificativa),
            cancellationToken).ConfigureAwait(false);
        return devolvida.IsFailure ? devolvida.ToActionResult(mapper) : Criada(devolvida.Value!);
    }

    private ObjectResult Criada(PreAnaliseDevolvidaDto devolvida)
    {
        Response.Headers.ETag = devolvida.ETag;
        return StatusCode(StatusCodes.Status201Created, devolvida);
    }
}
