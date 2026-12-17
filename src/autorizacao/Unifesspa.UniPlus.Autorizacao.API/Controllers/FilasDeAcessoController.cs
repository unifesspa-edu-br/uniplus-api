namespace Unifesspa.UniPlus.Autorizacao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.FilasDeAcesso;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Consultas agregadas das filas de acesso.</summary>
[ApiController]
[Authorize]
public sealed class FilasDeAcessoController : ControllerBase
{
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;

    public FilasDeAcessoController(IQueryBus queryBus, IDomainErrorMapper mapper)
    {
        _queryBus = queryBus;
        _mapper = mapper;
    }

    /// <summary>Obtém os totais das filas acessíveis; um valor nulo indica ausência de acesso à fila.</summary>
    [HttpGet("filas-de-acesso/totais")]
    [EndpointName("ObterTotaisDasFilasDeAcesso")]
    [EndpointSummary("Obtém os totais das filas de acesso")]
    [EndpointDescription("Devolve os totais de pendências das filas de providências, gestão de acessos e representante do controlador. Providências conta as efetivamente abertas, cuja concessão ainda está ativa; as prejudicadas, respondidas e atendidas ficam fora. Gestão de acessos conta os pedidos de concessão que aguardam o gestor de acessos; representante do controlador conta os pedidos que aguardam a proteção de dados. Cada total conta somente os itens pendentes na fila, independentemente da página das listagens. Valor nulo significa que a pessoa não tem acesso à fila; zero significa que a fila é acessível e não tem pendências. O endpoint não registra leitura dos itens. Quando há aceite de termo de confidencialidade pendente, o total da fila vem nulo.")]
    [VendorMediaType(Resource = "totais-das-filas-de-acesso", Versions = [1])]
    [ProducesResponseType(typeof(TotaisDasFilasDeAcessoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterTotais(CancellationToken cancellationToken)
    {
        Result<TotaisDasFilasDeAcessoDto> resultado = await _queryBus
            .Send(new ObterTotaisDasFilasDeAcessoQuery(), cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }
}
