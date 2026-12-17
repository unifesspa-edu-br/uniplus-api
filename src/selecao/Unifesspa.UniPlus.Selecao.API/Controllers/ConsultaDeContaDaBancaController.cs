namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using System.Globalization;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>Consulta da conta de uma pessoa pelo CPF, para quem designa na banca.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoId:guid}/fases/{faseId:guid}")]
public sealed class ConsultaDeContaDaBancaController(IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    private const string DescricaoDoCacheControl = "Sempre no-store: a resposta mostra o CPF informado e dado da conta.";
    private const string DescricaoDoRetryAfter = "Segundos que faltam para o período do limite terminar e a pessoa poder consultar de novo.";

    /// <summary>Procura a conta pelo CPF, para designar na banca da fase.</summary>
    [HttpPost("bancas/{bancaId:guid}/consulta-de-conta")]
    [EndpointName("ConsultarContaParaDesignacaoNaFase")]
    [VendorMediaType(Resource = "conta-para-designacao", Versions = [1])]
    [EmiteHeader("Cache-Control", DescricaoDoCacheControl)]
    [EmiteHeader("Retry-After", DescricaoDoRetryAfter, Status = "429", Inteiro = true)]
    [ProducesResponseType(typeof(ContaParaDesignacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> ConsultarNaFase(Guid processoId, Guid faseId, Guid bancaId, PedidoDeConsultaDeConta pedido,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        return ConsultarAsync(new(processoId, faseId, null, bancaId, pedido.Cpf), cancellationToken);
    }

    /// <summary>Procura a conta pelo CPF, para designar na banca da etapa.</summary>
    [HttpPost("etapas/{etapaId:guid}/bancas/{bancaId:guid}/consulta-de-conta")]
    [EndpointName("ConsultarContaParaDesignacaoNaEtapa")]
    [VendorMediaType(Resource = "conta-para-designacao", Versions = [1])]
    [EmiteHeader("Cache-Control", DescricaoDoCacheControl)]
    [EmiteHeader("Retry-After", DescricaoDoRetryAfter, Status = "429", Inteiro = true)]
    [ProducesResponseType(typeof(ContaParaDesignacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> ConsultarNaEtapa(Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, PedidoDeConsultaDeConta pedido,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        return ConsultarAsync(new(processoId, faseId, etapaId, bancaId, pedido.Cpf), cancellationToken);
    }

    private async Task<IActionResult> ConsultarAsync(ConsultarContaParaDesignacaoQuery consulta, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            Result<ContaParaDesignacaoDto> resultado = await consultas.Send(consulta, cancellationToken).ConfigureAwait(false);
            return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
        }
        catch (LimiteDeConsultasExcedidoException excedido)
        {
            Response.Headers.RetryAfter = SegundosParaTentarDeNovo(excedido.TempoRestante).ToString(CultureInfo.InvariantCulture);
            return Result.Failure(ConsultaDeContaErrors.LimiteDeConsultasExcedido()).ToActionResult(mapper);
        }
    }

    // O prazo sobe para o segundo inteiro seguinte: a pessoa que espera o valor informado já encontra o período vencido.
    private static long SegundosParaTentarDeNovo(TimeSpan tempoRestante) => Math.Max(1, (long)Math.Ceiling(tempoRestante.TotalSeconds));
}

/// <summary>O CPF completo da pessoa cuja conta se procura; só esta operação o recebe no pedido.</summary>
/// <param name="Cpf">O CPF, com ou sem pontuação.</param>
public sealed record PedidoDeConsultaDeConta(string? Cpf)
{
    /// <summary>Não imprime o CPF: o texto do objeto pode ir parar em registro de execução.</summary>
    public override string ToString() => nameof(PedidoDeConsultaDeConta);
}
