namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Vocabulários da classificação das inscrições.</summary>
[ApiController]
[Tags("Vocabularios")]
public sealed class VocabulariosDaClassificacaoController(IQueryBus queryBus) : ControllerBase
{
    /// <summary>Lista as causas pelas quais uma inscrição impede o cálculo da classificação, cada uma com a explicação do que significa.</summary>
    [HttpGet("vocabularios/causas-pendencia-calculo")]
    [EndpointName("ListarCausasDaPendenciaDoCalculo")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "causa-pendencia-calculo", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<CodigoComDescricao<CausaDaPendenciaDoCalculo>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarCausasDaPendenciaDoCalculo(CancellationToken cancellationToken)
    {
        IReadOnlyList<CodigoComDescricao<CausaDaPendenciaDoCalculo>> causas = await queryBus
            .Send(new ListarCausasDaPendenciaDoCalculoQuery(), cancellationToken).ConfigureAwait(false);
        return Ok(causas);
    }

    /// <summary>Lista as situações em que uma pessoa pode ficar num curso, num cálculo da classificação, na ordem em que se aplicam.</summary>
    [HttpGet("vocabularios/situacoes-no-curso")]
    [EndpointName("ListarSituacoesNoCurso")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "situacao-no-curso", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<CodigoComRotulo<SituacaoNoCurso>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarSituacoesNoCurso(CancellationToken cancellationToken)
    {
        IReadOnlyList<CodigoComRotulo<SituacaoNoCurso>> situacoes = await queryBus
            .Send(new ListarSituacoesNoCursoQuery(), cancellationToken).ConfigureAwait(false);
        return Ok(situacoes);
    }
}
