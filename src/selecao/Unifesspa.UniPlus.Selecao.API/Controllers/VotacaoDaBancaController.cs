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
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A votação de um cadastro na banca que decide por votação: o voto, a contagem, o parecer e a consulta.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/etapas/{etapaId:guid}/bancas/{bancaId:guid}/avaliacoes/{avaliacaoId:guid}")]
public sealed class VotacaoDaBancaController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Registra o voto sigiloso sobre o cadastro, ou o muda enquanto a votação está aberta.</summary>
    /// <remarks>
    /// Exige o <c>If-Match</c> com o <c>ETag</c> do cadastro aberto: se o cadastro ou os documentos mudaram depois, o voto é
    /// recusado. O voto de outra pessoa não muda o <c>ETag</c>.
    /// </remarks>
    [HttpPost("votos")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointName("RegistrarVotoNaAvaliacao")]
    [ExigeAtoDaBancaQueAnalisaCadastros(PermissaoSelecao.AvaliacoesAvaliar)]
    [ExigeOIfMatchDaAvaliacao]
    [PrecondicaoObrigatoria]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "voto-da-avaliacao", Versions = [1])]
    [ProducesResponseType(typeof(VotoDaVotacaoRegistradoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Votar([FromRoute] RotaDoCadastroDaBanca rota, [FromBody] RegistrarVotoRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        ArgumentNullException.ThrowIfNull(request);
        // O filtro já recusou o If-Match ausente ou malformado; aqui só se lê o valor que ele aceitou.
        PrecondicaoIfMatch precondicao = PrecondicaoDaAvaliacao.Exigir(ifMatch).Value!;
        Result<VotoDaVotacaoRegistradoDto> registrado = await commandBus.Send(new VotarNaAvaliacaoCommand(rota.ProcessoSeletivoId,
            AtoDaBancaNaRequisicao.Ato(HttpContext), rota.AvaliacaoId, precondicao, request.NumeroDaVotacao ?? 0, request.ParaVoto()),
            cancellationToken).ConfigureAwait(false);
        return registrado.IsFailure ? registrado.ToActionResult(mapper) : Criado(registrado.Value!);
    }

    /// <summary>Conta os votos e encerra a votação, a pedido de quem conduz a banca.</summary>
    [HttpPost("encerramentos")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointName("EncerrarVotacaoDaAvaliacao")]
    [ExigeAtoDaBancaQueAnalisaCadastros(PermissaoSelecao.AvaliacoesConduzir)]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "encerramento-da-votacao", Versions = [1])]
    [ProducesResponseType(typeof(EncerramentoDaVotacaoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Encerrar([FromRoute] RotaDoCadastroDaBanca rota, [FromBody] EncerrarVotacaoRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        ArgumentNullException.ThrowIfNull(request);
        Result<EncerramentoDaVotacaoDto> encerrada = await commandBus.Send(new EncerrarVotacaoCommand(rota.ProcessoSeletivoId,
            AtoDaBancaNaRequisicao.Ato(HttpContext), rota.AvaliacaoId, request.NumeroDaVotacao ?? 0), cancellationToken).ConfigureAwait(false);
        return encerrada.IsFailure ? encerrada.ToActionResult(mapper) : Criado(encerrada.Value!);
    }

    /// <summary>Registra o parecer sobre a votação que decidiu o cadastro.</summary>
    /// <remarks>
    /// Exige o <c>If-Match</c> com o <c>ETag</c> do cadastro aberto. Um novo registro sobre a mesma votação substitui o anterior.
    /// </remarks>
    [HttpPost("pareceres-da-votacao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointName("RegistrarParecerDaVotacao")]
    [ExigeAtoDaBancaQueAnalisaCadastros(PermissaoSelecao.AvaliacoesConduzir)]
    [ExigeOIfMatchDaAvaliacao]
    [PrecondicaoObrigatoria]
    [EmiteEsperaEsgotadaPelaTrava]
    [RequiresIdempotencyKey]
    [EmiteETag(Descricao = "Versão nova do cadastro, depois do parecer.")]
    [VendorMediaType(Resource = "parecer-da-votacao", Versions = [1])]
    [ProducesResponseType(typeof(ParecerDaVotacaoRegistradoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RegistrarParecer([FromRoute] RotaDoCadastroDaBanca rota,
        [FromBody] RegistrarParecerDaVotacaoRequest request, [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        ArgumentNullException.ThrowIfNull(request);
        PrecondicaoIfMatch precondicao = PrecondicaoDaAvaliacao.Exigir(ifMatch).Value!;
        Result<ParecerDaVotacaoRegistradoDto> registrado = await commandBus.Send(new RegistrarParecerDaVotacaoCommand(
            rota.ProcessoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), rota.AvaliacaoId, precondicao,
            request.NumeroDaVotacao ?? 0, request.ParaParecer()), cancellationToken).ConfigureAwait(false);
        return registrado.IsFailure ? registrado.ToActionResult(mapper) : ComAVersao(registrado.Value!);
    }

    /// <summary>
    /// A votação do cadastro, para quem compõe a banca. O voto é sigiloso: cada pessoa vê só o próprio. Depois da votação que decide
    /// o cadastro, a resposta traz o placar e, para quem conduz a banca, as observações dos votos separadas por sentido.
    /// </summary>
    [HttpGet("votacao")]
    [EndpointName("ObterVotacaoDaAvaliacao")]
    [ExigeLeituraDosCadastrosDaBanca(SoDaBancaQueAnalisa = true)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "votacao-da-avaliacao", Versions = [1])]
    [ProducesResponseType(typeof(VotacaoDaAvaliacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Obter([FromRoute] RotaDoCadastroDaBanca rota, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rota);
        Result<VotacaoDaAvaliacaoDto> votacao = await queryBus.Send(new ObterVotacaoDaAvaliacaoQuery(
            rota.ProcessoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), rota.AvaliacaoId), cancellationToken).ConfigureAwait(false);
        return votacao.IsSuccess ? Ok(votacao.Value!.ComCodigosPublicos(mapper)) : votacao.ToActionResult(mapper);
    }

    private ObjectResult Criado(object registrado) => StatusCode(StatusCodes.Status201Created, registrado);

    private ObjectResult ComAVersao(ParecerDaVotacaoRegistradoDto registrado)
    {
        Response.Headers.ETag = registrado.ETag;
        return Criado(registrado);
    }
}
