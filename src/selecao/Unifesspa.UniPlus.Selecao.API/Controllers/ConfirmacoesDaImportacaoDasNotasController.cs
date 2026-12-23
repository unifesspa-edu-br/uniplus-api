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
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

/// <summary>A confirmação, pela presidência da banca, de que a importação das notas do INEP terminou.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/etapas/{etapaId:guid}/confirmacoes-da-importacao-das-notas")]
public sealed class ConfirmacoesDaImportacaoDasNotasController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Confirma que a importação das notas terminou, e inicia o cálculo do resultado. Responde 200, com a confirmação já
    /// registrada, quando ela ainda vale e nada impede.
    /// </summary>
    [HttpPost]
    [EndpointName("ConfirmarImportacaoDasNotas")]
    [ExigeAtoDaBanca(PermissaoSelecao.NotasEnemImportar)]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "confirmacao-da-importacao-das-notas", Versions = [1])]
    [ProducesResponseType(typeof(ConfirmacaoDaImportacaoDasNotasDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ConfirmacaoDaImportacaoDasNotasDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Confirmar(Guid processoSeletivoId, Guid etapaId, CancellationToken cancellationToken)
    {
        Result<RegistroDaImportacaoConfirmada> resultado = await commandBus.Send(new ConfirmarImportacaoDasNotasCommand(
            processoSeletivoId, etapaId, AtoDaBancaNaRequisicao.Ato(HttpContext)), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } registro
            ? StatusCode(registro.Nova ? StatusCodes.Status201Created : StatusCodes.Status200OK, registro.Confirmacao)
            : resultado.ToActionResult(mapper);
    }

    /// <summary>Diz se a importação pode ser confirmada, o que falta e em que situação está o cálculo. Pode levar segundos, porque relê as inscrições.</summary>
    [HttpGet]
    [EndpointName("ObterSituacaoDaImportacaoDasNotas")]
    [ExigeAtoDaBanca(PermissaoSelecao.LotesDoRetornoDoInepConsultar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "situacao-da-importacao-das-notas", Versions = [1])]
    [ProducesResponseType(typeof(SituacaoDaImportacaoDasNotasDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Obter(Guid processoSeletivoId, Guid etapaId, CancellationToken cancellationToken)
    {
        Result<SituacaoDaImportacaoDasNotasDto> resultado = await queryBus.Send(new ObterSituacaoDaImportacaoDasNotasQuery(
            processoSeletivoId, etapaId, AtoDaBancaNaRequisicao.Ato(HttpContext)), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } situacao ? Ok(situacao.ComCodigosPublicos(mapper)) : resultado.ToActionResult(mapper);
    }

    /// <summary>Diz só se o cálculo iniciado pela confirmação ainda está em andamento. Não relê as inscrições e pode ser repetida pela tela.</summary>
    [HttpGet("andamento-do-calculo")]
    [EndpointName("ObterAndamentoDoCalculoDaClassificacao")]
    [ExigeAtoDaBanca(PermissaoSelecao.LotesDoRetornoDoInepConsultar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "andamento-do-calculo-da-classificacao", Versions = [1])]
    [ProducesResponseType(typeof(AndamentoDoCalculoDaClassificacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObterAndamento(Guid processoSeletivoId, Guid etapaId, CancellationToken cancellationToken)
    {
        Result<AndamentoDoCalculoDaClassificacaoDto> resultado = await queryBus.Send(new ObterAndamentoDoCalculoDaClassificacaoQuery(
            processoSeletivoId, etapaId, AtoDaBancaNaRequisicao.Ato(HttpContext)), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } andamento ? Ok(andamento) : resultado.ToActionResult(mapper);
    }
}
