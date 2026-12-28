namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Designações das bancas do processo.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoId:guid}/fases/{faseId:guid}")]
public sealed class DesignacoesDaBancaController(ICommandBus comandos, IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Consulta a composição da banca da fase.</summary>
    [HttpGet("bancas/{bancaId:guid}/composicao")]
    [EndpointName("ObterComposicaoDaBancaDaFase")]
    [VendorMediaType(Resource = "composicao-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(ComposicaoDaBancaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public Task<IActionResult> ObterNaFase(Guid processoId, Guid faseId, Guid bancaId, CancellationToken cancellationToken) =>
        ObterAsync(new(processoId, faseId, null, bancaId), cancellationToken);

    /// <summary>Consulta a composição da banca da etapa.</summary>
    [HttpGet("etapas/{etapaId:guid}/bancas/{bancaId:guid}/composicao")]
    [EndpointName("ObterComposicaoDaBancaDaEtapa")]
    [VendorMediaType(Resource = "composicao-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(ComposicaoDaBancaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public Task<IActionResult> ObterNaEtapa(Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        ObterAsync(new(processoId, faseId, etapaId, bancaId), cancellationToken);

    private async Task<IActionResult> ObterAsync(ObterComposicaoDaBancaQuery consulta, CancellationToken cancellationToken)
    {
        Result<ComposicaoDaBancaDto> resultado = await consultas.Send(consulta, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>Inclui integrante em montagem na banca da fase.</summary>
    [HttpPost("bancas/{bancaId:guid}/designacoes")]
    [EndpointName("IncluirIntegranteNaComposicaoDaBancaDaFase")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> IncluirNaFase(Guid processoId, Guid faseId, Guid bancaId, PedidoDeIntegrante pedido,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        return IncluirAsync(processoId, faseId, null, bancaId, pedido, cancellationToken);
    }

    /// <summary>Inclui integrante em montagem na banca da etapa.</summary>
    [HttpPost("etapas/{etapaId:guid}/bancas/{bancaId:guid}/designacoes")]
    [EndpointName("IncluirIntegranteNaComposicaoDaBancaDaEtapa")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> IncluirNaEtapa(Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, PedidoDeIntegrante pedido,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        return IncluirAsync(processoId, faseId, etapaId, bancaId, pedido, cancellationToken);
    }

    /// <summary>Retira integrante em montagem da banca da fase.</summary>
    [HttpDelete("bancas/{bancaId:guid}/designacoes/{designacaoId:guid}")]
    [EndpointName("RetirarIntegranteDaComposicaoDaBancaDaFase")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> RetirarNaFase(Guid processoId, Guid faseId, Guid bancaId, Guid designacaoId,
        CancellationToken cancellationToken) => RetirarAsync(new(processoId, faseId, null, bancaId, designacaoId), cancellationToken);

    /// <summary>Retira integrante em montagem da banca da etapa.</summary>
    [HttpDelete("etapas/{etapaId:guid}/bancas/{bancaId:guid}/designacoes/{designacaoId:guid}")]
    [EndpointName("RetirarIntegranteDaComposicaoDaBancaDaEtapa")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> RetirarNaEtapa(Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, Guid designacaoId,
        CancellationToken cancellationToken) => RetirarAsync(new(processoId, faseId, etapaId, bancaId, designacaoId), cancellationToken);

    /// <summary>Confirma a composição da banca da fase, designando as pessoas em montagem pelas portarias escolhidas.</summary>
    [HttpPost("bancas/{bancaId:guid}/designacoes/confirmacao")]
    [EndpointName("ConfirmarComposicaoDaBancaDaFase")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> ConfirmarNaFase(Guid processoId, Guid faseId, Guid bancaId,
        CancellationToken cancellationToken) =>
        ConfirmarAsync(new(processoId, faseId, null, bancaId), cancellationToken);

    /// <summary>Confirma a composição da banca da etapa, designando as pessoas em montagem pelas portarias escolhidas.</summary>
    [HttpPost("etapas/{etapaId:guid}/bancas/{bancaId:guid}/designacoes/confirmacao")]
    [EndpointName("ConfirmarComposicaoDaBancaDaEtapa")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> ConfirmarNaEtapa(Guid processoId, Guid faseId, Guid etapaId, Guid bancaId,
        CancellationToken cancellationToken) =>
        ConfirmarAsync(new(processoId, faseId, etapaId, bancaId), cancellationToken);

    private async Task<IActionResult> ConfirmarAsync(ConfirmarComposicaoDaBancaCommand comando, CancellationToken cancellationToken)
    {
        Result resultado = await comandos.Send(comando, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }

    private async Task<IActionResult> IncluirAsync(Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId,
        PedidoDeIntegrante pedido, CancellationToken cancellationToken)
    {
        TitularidadeNaBanca? titularidade = CatalogoDe<TitularidadeNaBanca>.TentarObter(pedido.Titularidade, out TitularidadeNaBanca t) ? t : null;
        FuncaoNaBanca? funcao = CatalogoDe<FuncaoNaBanca>.TentarObter(pedido.Funcao, out FuncaoNaBanca f) ? f : null;
        Result<Guid> resultado = await comandos.Send(new IncluirIntegranteNaComposicaoCommand(processoId, faseId, etapaId,
            bancaId, pedido.PessoaDaPortariaId, titularidade, funcao,
            pedido.VigenteDe, pedido.VigenteAte), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? StatusCode(StatusCodes.Status201Created, resultado.Value) : resultado.ToActionResult(mapper);
    }

    private async Task<IActionResult> RetirarAsync(RetirarIntegranteDaComposicaoCommand comando, CancellationToken cancellationToken)
    {
        Result resultado = await comandos.Send(comando, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }

    /// <summary>Revoga uma designação da banca da fase.</summary>
    [HttpPost("bancas/{bancaId:guid}/designacoes/{designacaoId:guid}/revogacao")]
    [EndpointName("RevogarDesignacaoNaBancaDaFase")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> RevogarNaFase(Guid processoId, Guid faseId, Guid bancaId, Guid designacaoId,
        CancellationToken cancellationToken) =>
        RevogarAsync(new RevogarDesignacaoNaBancaCommand(processoId, faseId, null, bancaId, designacaoId), cancellationToken);

    /// <summary>Revoga uma designação da banca da etapa.</summary>
    [HttpPost("etapas/{etapaId:guid}/bancas/{bancaId:guid}/designacoes/{designacaoId:guid}/revogacao")]
    [EndpointName("RevogarDesignacaoNaBancaDaEtapa")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> RevogarNaEtapa(Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, Guid designacaoId,
        CancellationToken cancellationToken) =>
        RevogarAsync(new RevogarDesignacaoNaBancaCommand(processoId, faseId, etapaId, bancaId, designacaoId), cancellationToken);

    private async Task<IActionResult> RevogarAsync(RevogarDesignacaoNaBancaCommand comando, CancellationToken cancellationToken)
    {
        Result resultado = await comandos.Send(comando, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }
}

/// <summary>Quem a unidade escolhe na portaria para a banca.</summary>
/// <param name="PessoaDaPortariaId">A pessoa como consta na portaria de designação.</param>
public sealed record PedidoDeIntegrante(Guid? PessoaDaPortariaId,
    [property: AceitaCodigosDe<TitularidadeNaBanca>] string? Titularidade,
    [property: AceitaCodigosDe<FuncaoNaBanca>] string? Funcao, DateTimeOffset? VigenteDe, DateTimeOffset? VigenteAte);
