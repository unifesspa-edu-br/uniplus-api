namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

/// <summary>Substituições nas bancas.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoId:guid}/fases/{faseId:guid}")]
public sealed class SubstituicoesDaBancaController(ICommandBus comandos, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Registra uma substituição na banca da fase.</summary>
    [HttpPost("bancas/{bancaId:guid}/substituicoes")]
    [EndpointName("RegistrarSubstituicaoDaPresidenciaDaBancaDaFase")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> RegistrarNaFase(Guid processoId, Guid faseId, Guid bancaId, PedidoDeSubstituicao pedido,
        CancellationToken cancellationToken) => RegistrarAsync(processoId, faseId, null, bancaId, pedido, cancellationToken);

    /// <summary>Registra uma substituição na banca da etapa.</summary>
    [HttpPost("etapas/{etapaId:guid}/bancas/{bancaId:guid}/substituicoes")]
    [EndpointName("RegistrarSubstituicaoDaPresidenciaDaBancaDaEtapa")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> RegistrarNaEtapa(Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, PedidoDeSubstituicao pedido,
        CancellationToken cancellationToken) => RegistrarAsync(processoId, faseId, etapaId, bancaId, pedido, cancellationToken);

    /// <summary>Antecipa o fim de uma substituição na banca da fase.</summary>
    [HttpPost("bancas/{bancaId:guid}/substituicoes/{substituicaoId:guid}/antecipacao-do-fim")]
    [EndpointName("AnteciparFimDaSubstituicaoDaBancaDaFase")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> AnteciparNaFase(Guid processoId, Guid faseId, Guid bancaId, Guid substituicaoId,
        CancellationToken cancellationToken) => AnteciparAsync(new(processoId, faseId, null, bancaId, substituicaoId), cancellationToken);

    /// <summary>Antecipa o fim de uma substituição na banca da etapa.</summary>
    [HttpPost("etapas/{etapaId:guid}/bancas/{bancaId:guid}/substituicoes/{substituicaoId:guid}/antecipacao-do-fim")]
    [EndpointName("AnteciparFimDaSubstituicaoDaBancaDaEtapa")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> AnteciparNaEtapa(Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, Guid substituicaoId,
        CancellationToken cancellationToken) => AnteciparAsync(new(processoId, faseId, etapaId, bancaId, substituicaoId), cancellationToken);

    private async Task<IActionResult> RegistrarAsync(Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId,
        PedidoDeSubstituicao pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<Guid> resultado = await comandos.Send(new RegistrarSubstituicaoNaBancaCommand(processoId, faseId, etapaId,
            bancaId, pedido.DesignacaoSubstituidaId, new(pedido.DesignacaoSubstitutaId,
                pedido.SuplenteDaPortaria is { } novo ? new SuplenteDaPortaria(novo.Emissor, novo.ContaId, novo.Nome, novo.NumeroDaPortaria) : null),
            new(pedido.Inicio, pedido.Fim, pedido.Motivo)), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? StatusCode(StatusCodes.Status201Created, resultado.Value) : resultado.ToActionResult(mapper);
    }

    private async Task<IActionResult> AnteciparAsync(AnteciparFimDaSubstituicaoCommand comando, CancellationToken cancellationToken)
    {
        Result resultado = await comandos.Send(comando, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }
}

/// <summary>
/// Dados da substituição na banca. A pessoa substituta é informada pela designação já existente na banca ou, no lugar dela,
/// pelos dados do suplente que só consta na portaria geral; exatamente uma das duas.
/// </summary>
/// <param name="DesignacaoSubstitutaId">Designação de suplente da banca, ou da vice-presidência quando a presidência é substituída.</param>
/// <param name="SuplenteDaPortaria">Suplente que só consta na portaria geral; a unidade o designa na banca no ato da substituição.</param>
public sealed record PedidoDeSubstituicao(Guid DesignacaoSubstituidaId, Guid? DesignacaoSubstitutaId,
    DateTimeOffset Inicio, DateTimeOffset Fim, string? Motivo, PedidoDeSuplenteDaPortaria? SuplenteDaPortaria = null)
{
    /// <inheritdoc />
    public override string ToString() => nameof(PedidoDeSubstituicao);
}

/// <summary>Pessoa que só consta na portaria geral e passa a substituir.</summary>
/// <param name="Nome">Nome informado pela unidade para exibição na lista; não é conferido contra a conta e não entra em nenhuma decisão. A pessoa é identificada por emissor e conta.</param>
/// <param name="NumeroDaPortaria">Número da portaria que fundamenta a designação do suplente na banca.</param>
public sealed record PedidoDeSuplenteDaPortaria(string Emissor, string ContaId, string? Nome, string? NumeroDaPortaria)
{
    /// <inheritdoc />
    public override string ToString() => nameof(PedidoDeSuplenteDaPortaria);
}
