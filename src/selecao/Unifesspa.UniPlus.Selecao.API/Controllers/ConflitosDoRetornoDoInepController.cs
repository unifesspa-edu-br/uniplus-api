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
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.ConflitosDoInep;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

/// <summary>Consulta e decide os conflitos do retorno do INEP.</summary>
[ApiController]
[Authorize]
public sealed class ConflitosDoRetornoDoInepController(IQueryBus queryBus, ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Registra a escolha da linha do conflito para o curso.</summary>
    [HttpPost(RotasDaEdicaoDoEnem.Base + "/conflitos/{ocorrenciaId:guid}/cursos/{ofertaCursoId:guid}/decisoes")]
    [EndpointName("DecidirConflitoDoRetornoDoInep")]
    [ExigeAtoDaBanca(PermissaoSelecao.NotasEnemResolverConflito)]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [VendorMediaType(Resource = "decisao-do-conflito-do-retorno-do-inep", Versions = [1])]
    [ProducesResponseType(typeof(DecisaoVigenteDoConflitoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Decidir(Guid processoSeletivoId, Guid etapaId, string edicao, Guid ocorrenciaId,
        Guid ofertaCursoId, [FromBody] DecidirConflitoDoRetornoDoInepRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var comando = new DecidirConflitoDoRetornoDoInepCommand(processoSeletivoId, etapaId, edicao,
            AtoDaBancaNaRequisicao.Ato(HttpContext), ocorrenciaId, ofertaCursoId, request.NumeroDaLinha, request.Justificativa);
        Result<DecisaoVigenteDoConflitoDto> resultado = await commandBus.Send(comando, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(mapper);
        }
        Response.Headers.CacheControl = "no-store";
        return Ok(resultado.Value);
    }

    /// <summary>Lista os conflitos das inscrições vigentes, com os pendentes primeiro.</summary>
    [HttpGet(RotasDaEdicaoDoEnem.Base + "/conflitos")]
    [EndpointName("ListarConflitosDoRetornoDoInep")]
    [ExigeAtoDaBanca(PermissaoSelecao.LotesDoRetornoDoInepConsultar)]
    [VendorMediaType(Resource = "conflito-do-retorno-do-inep", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<ConflitoDoRetornoDoInepDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid etapaId, string edicao, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>> resultado = await queryBus.Send(
            new ListarConflitosDoRetornoDoInepQuery(processoSeletivoId, etapaId, edicao,
                AtoDaBancaNaRequisicao.VersaoConfiguracaoAutorizada(HttpContext)), cancellationToken).ConfigureAwait(false);
        if (resultado.IsSuccess) Response.Headers.CacheControl = "no-store";
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>Obtém um conflito do retorno do INEP.</summary>
    [HttpGet(RotasDaEdicaoDoEnem.Base + "/conflitos/{ocorrenciaId:guid}")]
    [EndpointName("ObterConflitoDoRetornoDoInep")]
    [ExigeAtoDaBanca(PermissaoSelecao.LotesDoRetornoDoInepConsultar)]
    [VendorMediaType(Resource = "conflito-do-retorno-do-inep", Versions = [1])]
    [ProducesResponseType(typeof(ConflitoDoRetornoDoInepDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Obter(Guid processoSeletivoId, Guid etapaId, string edicao, Guid ocorrenciaId, CancellationToken cancellationToken)
    {
        Result<ConflitoDoRetornoDoInepDto> resultado = await queryBus.Send(
            new ObterConflitoDoRetornoDoInepQuery(processoSeletivoId, etapaId, edicao,
                AtoDaBancaNaRequisicao.VersaoConfiguracaoAutorizada(HttpContext), ocorrenciaId), cancellationToken).ConfigureAwait(false);
        if (resultado.IsSuccess) Response.Headers.CacheControl = "no-store";
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }
}
