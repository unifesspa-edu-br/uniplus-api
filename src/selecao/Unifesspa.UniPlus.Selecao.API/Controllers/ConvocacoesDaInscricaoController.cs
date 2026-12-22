namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.DTOs;
using Application.Queries.Convocacoes;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// As convocações de quem chama num processo seletivo e a habilitação de cada uma. A pessoa é resolvida pelo CPF e
/// pela conta do token.
/// </summary>
[ApiController]
[Authorize]
public sealed class ConvocacoesDaInscricaoController : ControllerBase
{
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;

    public ConvocacoesDaInscricaoController(IQueryBus queryBus, IDomainErrorMapper mapper)
    {
        _queryBus = queryBus;
        _mapper = mapper;
    }

    /// <summary>
    /// As convocações da inscrição do dono do token, da chamada mais antiga à mais recente, com os formulários que cada
    /// uma pede e o prazo de envio de cada um. A lista é vazia para quem não foi convocado.
    /// </summary>
    [HttpGet("processos-seletivos/{id:guid}/inscricao/convocacoes")]
    [EndpointName("ListarConvocacoesDaInscricao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "convocacoes-da-inscricao", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<ConvocacaoDaInscricaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(Guid id, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ConvocacaoDaInscricaoDto>> resultado = await _queryBus
            .Send(new ListarConvocacoesDaInscricaoQuery(id), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Um formulário que a convocação pede, na versão do edital fixada na chamada, com as respostas guardadas, os dados que
    /// ele usa sem perguntar e os documentos exigidos. Abrir não grava nada.
    /// </summary>
    [HttpGet("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/formularios/{codigo}")]
    [EndpointName("ObterFormularioDaConvocacao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "formulario-da-convocacao", Versions = [1])]
    [ProducesResponseType(typeof(FormularioDaConvocacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObterFormulario(Guid id, Guid convocacaoId, string codigo, CancellationToken cancellationToken)
    {
        Result<FormularioDaConvocacaoDto> resultado = await _queryBus
            .Send(new ObterFormularioDaConvocacaoQuery(id, convocacaoId, codigo), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Avalia, sem gravar nada, o que o dono do token tem na tela de um formulário da convocação: os documentos que o
    /// edital exige na fase da chamada, na modalidade em que a pessoa foi convocada. É prévia: não confere o prazo nem a
    /// obrigatoriedade.
    /// </summary>
    [HttpPost("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/formularios/{codigo}/avaliacoes")]
    [EndpointName("AvaliarFormularioDaConvocacao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "avaliacao-da-convocacao", Versions = [1])]
    [ProducesResponseType(typeof(DocumentosDaInscricaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Avaliar(
        Guid id, Guid convocacaoId, string codigo, [FromBody] AvaliacaoDaConvocacaoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<DocumentosDaInscricaoDto> resultado = await _queryBus
            .Send(new AvaliarFormularioDaConvocacaoQuery(id, convocacaoId, codigo, request), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }
}
