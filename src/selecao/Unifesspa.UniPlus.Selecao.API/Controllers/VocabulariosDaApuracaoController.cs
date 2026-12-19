namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>Vocabulários da apuração da homologação.</summary>
[ApiController]
[Tags("Vocabularios")]
public sealed class VocabulariosDaApuracaoController(IQueryBus queryBus) : ControllerBase
{
    /// <summary>Lista as sugestões na apuração.</summary>
    [HttpGet("vocabularios/sugestoes-apuracao")]
    [EndpointName("ListarSugestoesNaApuracao")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "sugestao-apuracao", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<CodigoComRotulo<SugestaoNaApuracao>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarSugestoesNaApuracao(CancellationToken cancellationToken)
    {
        IReadOnlyList<CodigoComRotulo<SugestaoNaApuracao>> opcoes = await queryBus
            .Send(new ListarSugestoesNaApuracaoQuery(), cancellationToken).ConfigureAwait(false);
        return Ok(opcoes);
    }

    /// <summary>Lista as situações do parecer na apuração.</summary>
    [HttpGet("vocabularios/situacoes-parecer-apuracao")]
    [EndpointName("ListarSituacoesDoParecerNaApuracao")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "situacao-parecer-apuracao", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<CodigoComRotulo<SituacaoDoParecerNaApuracao>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarSituacoesDoParecerNaApuracao(CancellationToken cancellationToken)
    {
        IReadOnlyList<CodigoComRotulo<SituacaoDoParecerNaApuracao>> opcoes = await queryBus
            .Send(new ListarSituacoesDoParecerNaApuracaoQuery(), cancellationToken).ConfigureAwait(false);
        return Ok(opcoes);
    }
    /// <summary>Lista os motivos da indicação da nota.</summary>
    [HttpGet("vocabularios/motivos-da-indicacao-da-nota")]
    [EndpointName("ListarMotivosDaIndicacaoDaNota")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "motivo-da-indicacao-da-nota", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<CodigoComRotulo<MotivoDaIndicacaoDaNota>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarMotivosDaIndicacaoDaNota(CancellationToken cancellationToken)
    {
        IReadOnlyList<CodigoComRotulo<MotivoDaIndicacaoDaNota>> opcoes = await queryBus
            .Send(new ListarMotivosDaIndicacaoDaNotaQuery(), cancellationToken).ConfigureAwait(false);
        return Ok(opcoes);
    }
}
