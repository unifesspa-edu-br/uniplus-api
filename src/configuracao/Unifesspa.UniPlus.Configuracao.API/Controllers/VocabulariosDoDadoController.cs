namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Vocabulários dos dados do catálogo.</summary>
[ApiController]
[Tags("Vocabularios")]
public sealed class VocabulariosDoDadoController(IQueryBus queryBus) : ControllerBase
{
    /// <summary>Lista os tipos de dado com código e rótulo.</summary>
    [HttpGet("vocabularios/tipos-do-dado")]
    [EndpointName("ListarTiposDoDado")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "tipo-do-dado", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<CodigoComRotulo<TipoDoDado>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarTiposDoDado(CancellationToken cancellationToken) =>
        Ok(await queryBus.Send(new ListarTiposDoDadoQuery(), cancellationToken).ConfigureAwait(false));

    /// <summary>Lista as quantidades de valores com código e rótulo.</summary>
    [HttpGet("vocabularios/quantidades-de-valores")]
    [EndpointName("ListarQuantidadesDeValores")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "quantidade-de-valores", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<CodigoComRotulo<QuantidadeDeValores>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarQuantidadesDeValores(CancellationToken cancellationToken) =>
        Ok(await queryBus.Send(new ListarQuantidadesDeValoresQuery(), cancellationToken).ConfigureAwait(false));

    /// <summary>Lista as origens dos dados com código e rótulo.</summary>
    [HttpGet("vocabularios/origens-dado")]
    [EndpointName("ListarOrigensDado")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "origem-dado", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<CodigoComRotulo<OrigemDado>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarOrigensDado(CancellationToken cancellationToken) =>
        Ok(await queryBus.Send(new ListarOrigensDadoQuery(), cancellationToken).ConfigureAwait(false));

    /// <summary>Lista as fontes de valores dos dados com código e rótulo.</summary>
    [HttpGet("vocabularios/fontes-valores-dado")]
    [EndpointName("ListarFontesValoresDado")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "fonte-valores-dado", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<CodigoComRotulo<FonteValoresDado>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarFontesValoresDado(CancellationToken cancellationToken) =>
        Ok(await queryBus.Send(new ListarFontesValoresDadoQuery(), cancellationToken).ConfigureAwait(false));

    /// <summary>Lista os formatos de texto com código e rótulo.</summary>
    [HttpGet("vocabularios/formatos-texto")]
    [EndpointName("ListarFormatosTexto")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "formato-texto", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<CodigoComRotulo<FormatoTexto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarFormatosTexto(CancellationToken cancellationToken) =>
        Ok(await queryBus.Send(new ListarFormatosTextoQuery(), cancellationToken).ConfigureAwait(false));

    /// <summary>Lista os escopos dos dados com código e rótulo.</summary>
    [HttpGet("vocabularios/escopos-dado")]
    [EndpointName("ListarEscoposDado")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "escopo-dado", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<CodigoComRotulo<EscopoDado>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarEscoposDado(CancellationToken cancellationToken) =>
        Ok(await queryBus.Send(new ListarEscoposDadoQuery(), cancellationToken).ConfigureAwait(false));

    /// <summary>Lista os componentes de exibição com código e rótulo.</summary>
    [HttpGet("vocabularios/componentes-de-exibicao")]
    [EndpointName("ListarComponentesDeExibicao")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "componente-de-exibicao", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<CodigoComRotulo<ComponenteDeExibicao>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarComponentesDeExibicao(CancellationToken cancellationToken) =>
        Ok(await queryBus.Send(new ListarComponentesDeExibicaoQuery(), cancellationToken).ConfigureAwait(false));

    /// <summary>Lista as hipóteses legais de tratamento com código e rótulo.</summary>
    [HttpGet("vocabularios/hipoteses-legais-tratamento")]
    [EndpointName("ListarHipotesesLegaisTratamento")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "hipotese-legal-tratamento", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<CodigoComRotulo<HipoteseLegalTratamento>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarHipotesesLegaisTratamento(CancellationToken cancellationToken) =>
        Ok(await queryBus.Send(new ListarHipotesesLegaisTratamentoQuery(), cancellationToken).ConfigureAwait(false));
}
