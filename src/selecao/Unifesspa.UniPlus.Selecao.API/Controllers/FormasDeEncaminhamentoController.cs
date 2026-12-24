namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Modo de distribuição das pessoas entre as bancas de cada análise, que a unidade responsável pela fase define.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}")]
[ResponseCache(NoStore = true)]
public sealed class FormasDeEncaminhamentoController(IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    private const string DescricaoDoETag =
        "A revisão do modo de distribuição das pessoas em vigor, a enviar no If-Match ao definir o modo. Vale \"0\" enquanto a unidade não o definiu.";

    /// <summary>
    /// Lista as análises da fase e das etapas dela em que a unidade define o modo de distribuição das pessoas entre as bancas.
    /// </summary>
    /// <remarks>
    /// Só aparecem as análises que recebem pessoas convocadas em chamada; sem fase organizada em chamadas, a lista vem vazia. Cada
    /// análise é identificada pela primeira banca que o edital declara para ela.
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
