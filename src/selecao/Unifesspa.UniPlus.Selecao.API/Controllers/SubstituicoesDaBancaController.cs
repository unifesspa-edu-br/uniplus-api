namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

/// <summary>Substituições da presidência das bancas.</summary>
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
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> RegistrarNaFase(Guid processoId, Guid faseId, Guid bancaId, PedidoDeSubstituicao pedido,
        CancellationToken cancellationToken) => RegistrarAsync(processoId, faseId, null, bancaId, pedido, cancellationToken);

    /// <summary>Registra uma substituição na banca da etapa.</summary>
    [HttpPost("etapas/{etapaId:guid}/bancas/{bancaId:guid}/substituicoes")]
    [EndpointName("RegistrarSubstituicaoDaPresidenciaDaBancaDaEtapa")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> RegistrarNaEtapa(Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, PedidoDeSubstituicao pedido,
        CancellationToken cancellationToken) => RegistrarAsync(processoId, faseId, etapaId, bancaId, pedido, cancellationToken);

    /// <summary>Antecipa o fim de uma substituição na banca da fase.</summary>
    [HttpPost("bancas/{bancaId:guid}/substituicoes/{substituicaoId:guid}/antecipacao-do-fim")]
    [EndpointName("AnteciparFimDaSubstituicaoDaBancaDaFase")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> AnteciparNaFase(Guid processoId, Guid faseId, Guid bancaId, Guid substituicaoId,
        CancellationToken cancellationToken) => AnteciparAsync(new(processoId, faseId, null, bancaId, substituicaoId), cancellationToken);

    /// <summary>Antecipa o fim de uma substituição na banca da etapa.</summary>
    [HttpPost("etapas/{etapaId:guid}/bancas/{bancaId:guid}/substituicoes/{substituicaoId:guid}/antecipacao-do-fim")]
    [EndpointName("AnteciparFimDaSubstituicaoDaBancaDaEtapa")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> AnteciparNaEtapa(Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, Guid substituicaoId,
        CancellationToken cancellationToken) => AnteciparAsync(new(processoId, faseId, etapaId, bancaId, substituicaoId), cancellationToken);

    private async Task<IActionResult> RegistrarAsync(Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId,
        PedidoDeSubstituicao pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<Guid> resultado = await comandos.Send(new RegistrarSubstituicaoDaPresidenciaCommand(processoId, faseId, etapaId,
            bancaId, pedido.DesignacaoSubstituidaId, pedido.DesignacaoSubstitutaId, pedido.Inicio, pedido.Fim, pedido.Motivo), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? StatusCode(StatusCodes.Status201Created, resultado.Value) : resultado.ToActionResult(mapper);
    }

    private async Task<IActionResult> AnteciparAsync(AnteciparFimDaSubstituicaoCommand comando, CancellationToken cancellationToken)
    {
        Result resultado = await comandos.Send(comando, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }
}

/// <summary>Dados da substituição da presidência.</summary>
public sealed record PedidoDeSubstituicao(Guid DesignacaoSubstituidaId, Guid DesignacaoSubstitutaId,
    DateTimeOffset Inicio, DateTimeOffset Fim, string? Motivo)
{
    /// <inheritdoc />
    public override string ToString() => nameof(PedidoDeSubstituicao);
}
