namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Marcação e alteração das sessões de uma banca de etapa, por quem a conduz, ou pela unidade que cuida das bancas quando também
/// está designado à banca ou indica a banca das pessoas convocadas, e registro da presença por quem a conduz.</summary>
/// <remarks>As respostas trazem só o identificador e a versão da sessão: ficam guardadas para repetição, sem nova conferência de acesso.</remarks>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/etapas/{etapaId:guid}/bancas/{bancaId:guid}/sessoes")]
public sealed class SessoesDaBancaController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    private const string DescricaoDoSelo = "A versão da sessão depois da gravação, para o If-Match da próxima mudança.";

    /// <summary>Marca uma sessão da banca com pessoas convocadas de uma chamada, todas ou nenhuma.</summary>
    [HttpPost]
    [EndpointName("AgendarSessaoDaBanca")]
    [ExigeAgendaDasBancas(PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar)]
    [RequiresIdempotencyKey]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [VendorMediaType(Resource = "sessao-da-banca-gravada", Versions = [1])]
    [ProducesResponseType(typeof(SessaoDaBancaGravadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Agendar(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId,
        [FromBody] AgendarSessaoDaBancaRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        DadosDaSessaoNoPedido dados = new(request.Inicio, request.Termino, request.Local);
        return Resposta(await commandBus.Send(new AgendarSessaoDaBancaCommand(processoSeletivoId, AcessoAAgendaNaRequisicao.Acesso(HttpContext),
            request.ChamadaId, dados, ParticipanteDaSessaoRequest.ParaOComando(request.Participantes), request.MotivoDaRemarcacao),
            cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Muda a data, o horário ou o local de uma sessão, antes do início ou depois do término.</summary>
    [HttpPost("{sessaoId:guid}/alteracoes")]
    [EndpointName("AlterarSessaoDaBanca")]
    [ExigeAgendaDasBancas(PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar)]
    [RequiresIdempotencyKey]
    [PrecondicaoObrigatoria]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [VendorMediaType(Resource = "sessao-da-banca-gravada", Versions = [1])]
    [ProducesResponseType(typeof(SessaoDaBancaGravadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Alterar(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, Guid sessaoId,
        [FromHeader(Name = "If-Match")] string? ifMatch, [FromBody] AlterarSessaoDaBancaRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<PrecondicaoIfMatch> precondicao = PrecondicaoDaSessaoDaBanca.Exigir(ifMatch);
        if (precondicao.IsFailure) return precondicao.ToActionResult(mapper);
        DadosDaSessaoNoPedido dados = new(request.Inicio, request.Termino, request.Local);
        return Resposta(await commandBus.Send(new AlterarSessaoDaBancaCommand(
            Alvo(processoSeletivoId, sessaoId, precondicao.Value!), dados, request.MotivoDaRemarcacao), HttpContext.RequestAborted)
            .ConfigureAwait(false));
    }

    /// <summary>Põe pessoas convocadas em uma sessão já marcada, inclusive as que saem de outra, todas ou nenhuma.</summary>
    [HttpPost("{sessaoId:guid}/participantes")]
    [EndpointName("IncluirParticipantesNaSessaoDaBanca")]
    [ExigeAgendaDasBancas(PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar)]
    [RequiresIdempotencyKey]
    [PrecondicaoObrigatoria]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [VendorMediaType(Resource = "sessao-da-banca-gravada", Versions = [1])]
    [ProducesResponseType(typeof(SessaoDaBancaGravadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> IncluirParticipantes(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, Guid sessaoId,
        [FromHeader(Name = "If-Match")] string? ifMatch, [FromBody] IncluirParticipantesNaSessaoRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<PrecondicaoIfMatch> precondicao = PrecondicaoDaSessaoDaBanca.Exigir(ifMatch);
        if (precondicao.IsFailure) return precondicao.ToActionResult(mapper);
        return Resposta(await commandBus.Send(new IncluirParticipantesNaSessaoCommand(Alvo(processoSeletivoId, sessaoId, precondicao.Value!),
            ParticipanteDaSessaoRequest.ParaOComando(request.Participantes), request.MotivoDaRemarcacao), HttpContext.RequestAborted)
            .ConfigureAwait(false));
    }

    /// <summary>Informa à mão o link da entrevista, o da discussão ou os dois, a qualquer momento da sessão.</summary>
    [HttpPost("{sessaoId:guid}/links")]
    [EndpointName("InformarLinksDaSessaoDaBanca")]
    [ExigeAgendaDasBancas(PermissaoSelecao.SessoesDaBancaConduzir)]
    [RequiresIdempotencyKey]
    [PrecondicaoObrigatoria]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [VendorMediaType(Resource = "sessao-da-banca-gravada", Versions = [1])]
    [ProducesResponseType(typeof(SessaoDaBancaGravadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> InformarLinks(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, Guid sessaoId,
        [FromHeader(Name = "If-Match")] string? ifMatch, [FromBody] InformarLinksDaSessaoRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<PrecondicaoIfMatch> precondicao = PrecondicaoDaSessaoDaBanca.Exigir(ifMatch);
        if (precondicao.IsFailure) return precondicao.ToActionResult(mapper);
        LinksPedidos links = new(request.LinkDaEntrevista, request.LinkDaDiscussao);
        return Resposta(await commandBus.Send(new InformarLinksDaSessaoCommand(
            Alvo(processoSeletivoId, sessaoId, precondicao.Value!), links), HttpContext.RequestAborted).ConfigureAwait(false));
    }

    /// <summary>Tenta novamente o trabalho pendente das salas da sessão.</summary>
    [HttpPost("{sessaoId:guid}/salas/tentativas")]
    [EndpointName("TentarDeNovoAsSalasDaSessaoDaBanca")]
    [ExigeAgendaDasBancas(PermissaoSelecao.SessoesDaBancaConduzir)]
    [RequiresIdempotencyKey]
    [PrecondicaoObrigatoria]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> TentarSalasDeNovo(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, Guid sessaoId,
        [FromHeader(Name = "If-Match")] string? ifMatch)
    {
        Result<PrecondicaoIfMatch> precondicao = PrecondicaoDaSessaoDaBanca.Exigir(ifMatch);
        if (precondicao.IsFailure) return precondicao.ToActionResult(mapper);
        Result<SessaoDaBancaGravadaDto> resultado = await commandBus.Send(new TentarSalasDeNovoCommand(
            Alvo(processoSeletivoId, sessaoId, precondicao.Value!)), HttpContext.RequestAborted).ConfigureAwait(false);
        if (resultado.IsFailure) return resultado.ToActionResult(mapper);
        Response.Headers.ETag = SessaoAgendada.ETagDaVersao(resultado.Value!.VersaoDaSessao);
        return NoContent();
    }

    /// <summary>
    /// Registra a presença, a partir do início da sessão, ou a falta, depois da tolerância de atraso, ou corrige o que já se registrou.
    /// A falta é recusada para quem já tem voto ou parecer que vale. Grava todos os registros do pedido ou nenhum.
    /// </summary>
    [HttpPost("{sessaoId:guid}/presencas")]
    [EndpointName("RegistrarPresencasNaSessaoDaBanca")]
    [ExigeAgendaDasBancas(PermissaoSelecao.SessoesDaBancaRegistrarPresenca)]
    [RequiresIdempotencyKey]
    [PrecondicaoObrigatoria]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [VendorMediaType(Resource = "sessao-da-banca-gravada", Versions = [1])]
    [ProducesResponseType(typeof(SessaoDaBancaGravadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RegistrarPresencas(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, Guid sessaoId,
        [FromHeader(Name = "If-Match")] string? ifMatch, [FromBody] RegistrarPresencasRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<PrecondicaoIfMatch> precondicao = PrecondicaoDaSessaoDaBanca.Exigir(ifMatch);
        if (precondicao.IsFailure) return precondicao.ToActionResult(mapper);
        return Resposta(await commandBus.Send(new RegistrarPresencasCommand(Alvo(processoSeletivoId, sessaoId, precondicao.Value!),
            request.ParaOComando(), request.JustificativaDaCorrecao), HttpContext.RequestAborted).ConfigureAwait(false));
    }

    private SessaoAAlterar Alvo(Guid processoId, Guid sessaoId, PrecondicaoIfMatch precondicao) =>
        new(processoId, AcessoAAgendaNaRequisicao.Acesso(HttpContext), sessaoId, precondicao);

    private IActionResult Resposta(Result<SessaoDaBancaGravadaDto> gravada)
    {
        if (gravada.IsFailure) return gravada.ToActionResult(mapper);
        Response.Headers.ETag = SessaoAgendada.ETagDaVersao(gravada.Value!.VersaoDaSessao);
        return StatusCode(StatusCodes.Status201Created, gravada.Value);
    }
}
