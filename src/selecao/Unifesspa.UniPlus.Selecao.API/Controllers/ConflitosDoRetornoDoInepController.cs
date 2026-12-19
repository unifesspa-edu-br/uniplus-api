namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

/// <summary>Consulta os conflitos do retorno do INEP.</summary>
[ApiController]
[Authorize]
public sealed class ConflitosDoRetornoDoInepController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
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
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }
}
