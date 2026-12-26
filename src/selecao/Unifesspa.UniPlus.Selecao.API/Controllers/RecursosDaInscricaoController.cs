namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O recurso da própria pessoa candidata contra um resultado preliminar. A inscrição é a do dono do token; há um recurso por
/// inscrição e prazo, por isso o prazo identifica o recurso no endereço.
/// </summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{id:guid}/inscricao/recursos")]
public sealed class RecursosDaInscricaoController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    private readonly ICommandBus _commandBus = commandBus;
    private readonly IQueryBus _queryBus = queryBus;
    private readonly IDomainErrorMapper _mapper = mapper;

    /// <summary>
    /// Os prazos de recurso que dizem respeito à pessoa, com o que ela pode fazer em cada um. O prazo a que ela não tem direito não
    /// aparece; o encerrado aparece com o impedimento.
    /// </summary>
    [HttpGet]
    [EndpointName("ListarRecursosDaInscricao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recursos-da-inscricao", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<RecursoDaInscricaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(Guid id, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<RecursoDaInscricaoDto>> resultado = await _queryBus.Send(new ListarRecursosDaInscricaoQuery(id), cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value!.Select(recurso => recurso.ComCodigosPublicos(_mapper)).ToArray())
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>O formulário do recurso, na versão do edital que rege o prazo.</summary>
    [HttpGet("{prazoId:guid}/formulario")]
    [EndpointName("ObterFormularioDoRecurso")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "formulario-do-recurso", Versions = [1])]
    [ProducesResponseType(typeof(FormularioDoRecursoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObterFormulario(Guid id, Guid prazoId, CancellationToken cancellationToken)
    {
        Result<FormularioDoRecursoDto> resultado = await _queryBus.Send(new ObterFormularioDoRecursoQuery(id, prazoId), cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>A última versão do recurso, com o <c>ETag</c> que a alteração devolve no <c>If-Match</c>.</summary>
    [HttpGet("{prazoId:guid}")]
    [EndpointName("ObterRecurso")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recurso", Versions = [1])]
    [ProducesResponseType(typeof(RecursoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Obter(Guid id, Guid prazoId, CancellationToken cancellationToken)
    {
        Result<RecursoDto> resultado = await _queryBus.Send(new ObterRecursoQuery(id, prazoId), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }

        Response.Headers.ETag = resultado.Value!.ETag;

        return Ok(resultado.Value);
    }

    /// <summary>As versões enviadas do recurso; vale a última.</summary>
    [HttpGet("{prazoId:guid}/versoes")]
    [EndpointName("ListarVersoesDoRecurso")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "versoes-do-recurso", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<VersaoDoRecursoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarVersoes(Guid id, Guid prazoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<VersaoDoRecursoDto>> resultado = await _queryBus.Send(new ListarVersoesDoRecursoQuery(id, prazoId), cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>O comprovante de uma versão enviada do recurso.</summary>
    [HttpGet("{prazoId:guid}/versoes/{numero:int}")]
    [EndpointName("ObterComprovanteDoRecurso")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "comprovante-do-recurso", Versions = [1])]
    [ProducesResponseType(typeof(ComprovanteDoRecursoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterComprovante(Guid id, Guid prazoId, int numero, CancellationToken cancellationToken)
    {
        Result<ComprovanteDoRecursoDto> resultado = await _queryBus.Send(new ObterComprovanteDoRecursoQuery(id, prazoId, numero), cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Apresenta o recurso. O reenvio do mesmo conteúdo devolve 200 com o recibo já emitido, mesmo depois do fim do prazo; outro
    /// conteúdo é recusado, porque a mudança se faz pela alteração.
    /// </summary>
    [HttpPost("{prazoId:guid}")]
    [EndpointName("ApresentarRecurso")]
    [RequiresIdempotencyKey]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recibo-do-recurso", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDoRecursoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ReciboDoRecursoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [EmiteEsperaEsgotadaPelaTrava]
    public async Task<IActionResult> Apresentar(
        Guid id, Guid prazoId, [FromBody] RecursoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<RecursoRecebidoDto> resultado = await _commandBus
            .Send(new ApresentarRecursoCommand(id, prazoId, request), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }

        return resultado.Value!.Criado ? StatusCode(StatusCodes.Status201Created, resultado.Value.Recibo) : Ok(resultado.Value.Recibo);
    }

    /// <summary>
    /// Altera o recurso enquanto o prazo está aberto, com uma versão nova; as anteriores continuam guardadas. Exige <c>If-Match</c>
    /// com o <c>ETag</c> da última versão. O corpo é completo: o que não volta sai da nova versão, menos as decisões já contestadas,
    /// que têm de voltar todas.
    /// </summary>
    [HttpPut("{prazoId:guid}")]
    [EndpointName("AlterarRecurso")]
    [RequiresIdempotencyKey]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recibo-do-recurso", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDoRecursoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [EmiteEsperaEsgotadaPelaTrava]
    public async Task<IActionResult> Alterar(
        Guid id, Guid prazoId, [FromBody] RecursoRequest request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<PrecondicaoIfMatch> analise = IfMatchHeader.Analisar(ifMatch);
        if (analise.IsFailure)
        {
            return analise.ToActionResult(_mapper);
        }

        Result<RecursoRecebidoDto> resultado = await _commandBus
            .Send(new AlterarRecursoCommand(id, prazoId, request, analise.Value!), cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value!.Recibo) : resultado.ToActionResult(_mapper);
    }
}
