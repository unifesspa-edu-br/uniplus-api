namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Modo de distribuição das pessoas entre as bancas de cada análise, que a unidade define.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}")]
[ResponseCache(NoStore = true)]
public sealed class FormasDeEncaminhamentoController(ICommandBus comandos, IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    private const string DescricaoDoETag =
        "A revisão do modo de distribuição das pessoas em vigor, a enviar no If-Match ao definir o modo. Vale \"0\" enquanto a unidade não o definiu.";

    /// <summary>
    /// Lista as análises da fase e das etapas dela em que a unidade define o modo de distribuição das pessoas entre as bancas, e as que
    /// julgam recurso, com as bancas de cada uma.
    /// </summary>
    /// <remarks>
    /// Fora as que julgam recurso, só aparecem as análises que recebem pessoas convocadas em chamada. Cada análise é identificada pela
    /// primeira banca que o edital declara para ela. As bancas do edital e as que a unidade cadastrou vêm juntas, inclusive as encerradas.
    /// </remarks>
    [HttpGet("analises-com-bancas")]
    [EndpointName("ListarAnalisesComBancas")]
    [VendorMediaType(Resource = "analises-com-bancas", Versions = [1])]
    [ProducesResponseType(typeof(AnalisesComBancasDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken)
    {
        Result<AnalisesComBancasDto> resultado = await consultas
            .Send(new ListarAnalisesComBancasQuery(processoSeletivoId, faseId), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>Consulta o modo de distribuição das pessoas de uma análise da fase e o histórico das mudanças.</summary>
    [HttpGet("bancas/{bancaDeclaradaId:guid}/forma-de-encaminhamento")]
    [EndpointName("ObterFormaDeEncaminhamentoDaAnaliseDaFase")]
    [VendorMediaType(Resource = "forma-de-encaminhamento", Versions = [1])]
    [EmiteETag(Descricao = DescricaoDoETag)]
    [ProducesResponseType(typeof(FormaDeEncaminhamentoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public Task<IActionResult> ObterNaFase(Guid processoSeletivoId, Guid faseId, Guid bancaDeclaradaId, CancellationToken cancellationToken) =>
        ObterAsync(new(processoSeletivoId, faseId, null, bancaDeclaradaId), cancellationToken);

    /// <summary>Consulta o modo de distribuição das pessoas de uma análise da etapa e o histórico das mudanças.</summary>
    [HttpGet("etapas/{etapaId:guid}/bancas/{bancaDeclaradaId:guid}/forma-de-encaminhamento")]
    [EndpointName("ObterFormaDeEncaminhamentoDaAnaliseDaEtapa")]
    [VendorMediaType(Resource = "forma-de-encaminhamento", Versions = [1])]
    [EmiteETag(Descricao = DescricaoDoETag)]
    [ProducesResponseType(typeof(FormaDeEncaminhamentoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public Task<IActionResult> ObterNaEtapa(
        Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaDeclaradaId, CancellationToken cancellationToken) =>
        ObterAsync(new(processoSeletivoId, faseId, etapaId, bancaDeclaradaId), cancellationToken);

    /// <summary>Define o modo de distribuição das pessoas de uma análise da fase, a partir da revisão lida.</summary>
    /// <remarks>
    /// A primeira definição envia <c>If-Match: "0"</c> e fica registrada mesmo quando repete o modo manual que já valia. Repetir o modo
    /// já definido, com a revisão em vigor, responde 200 sem registro novo. O curinga <c>*</c> é recusado como ausência do cabeçalho.
    /// </remarks>
    [HttpPut("bancas/{bancaDeclaradaId:guid}/forma-de-encaminhamento")]
    [EndpointName("DefinirFormaDeEncaminhamentoDaAnaliseDaFase")]
    [VendorMediaType(Resource = "forma-de-encaminhamento", Versions = [1])]
    [Consumes("application/json")]
    [PrecondicaoObrigatoria]
    [EmiteETag(Descricao = DescricaoDoETag)]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(FormaDeEncaminhamentoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> DefinirNaFase(
        Guid processoSeletivoId, Guid faseId, Guid bancaDeclaradaId, PedidoDeFormaDeEncaminhamento pedido,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        DefinirAsync(new(processoSeletivoId, faseId, null, bancaDeclaradaId), pedido, ifMatch, cancellationToken);

    /// <summary>Define o modo de distribuição das pessoas de uma análise da etapa, a partir da revisão lida.</summary>
    /// <remarks>As mesmas regras da análise da fase.</remarks>
    [HttpPut("etapas/{etapaId:guid}/bancas/{bancaDeclaradaId:guid}/forma-de-encaminhamento")]
    [EndpointName("DefinirFormaDeEncaminhamentoDaAnaliseDaEtapa")]
    [VendorMediaType(Resource = "forma-de-encaminhamento", Versions = [1])]
    [Consumes("application/json")]
    [PrecondicaoObrigatoria]
    [EmiteETag(Descricao = DescricaoDoETag)]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(FormaDeEncaminhamentoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> DefinirNaEtapa(
        Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaDeclaradaId, PedidoDeFormaDeEncaminhamento pedido,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        DefinirAsync(new(processoSeletivoId, faseId, etapaId, bancaDeclaradaId), pedido, ifMatch, cancellationToken);

    private async Task<IActionResult> DefinirAsync(
        LugarDaAnalise lugar, PedidoDeFormaDeEncaminhamento pedido, string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<PrecondicaoIfMatch> precondicao = IfMatchHeader.Analisar(ifMatch);
        if (precondicao.IsFailure)
        {
            return precondicao.ToActionResult(mapper);
        }

        FormaDeEncaminhamento? forma = CatalogoDe<FormaDeEncaminhamento>
            .TentarObter(pedido.FormaDeEncaminhamento, out FormaDeEncaminhamento informada) ? informada : null;
        return Responder(await comandos
            .Send(new DefinirFormaDeEncaminhamentoCommand(lugar, forma, precondicao.Value!), cancellationToken).ConfigureAwait(false));
    }

    private async Task<IActionResult> ObterAsync(LugarDaAnalise lugar, CancellationToken cancellationToken) =>
        Responder(await consultas.Send(new ObterFormaDeEncaminhamentoQuery(lugar), cancellationToken).ConfigureAwait(false));

    private IActionResult Responder(Result<FormaDeEncaminhamentoLidaDto> resultado)
    {
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(mapper);
        }

        Response.Headers.ETag = resultado.Value!.ETag;
        return Ok(resultado.Value.Forma);
    }
}
