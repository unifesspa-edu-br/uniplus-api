namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using System.Diagnostics.CodeAnalysis;

using Application.Commands.Inscricoes;
using Application.DTOs;
using Application.DTOs.Comprovantes;
using Application.Queries.Inscricoes;

using Http;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A inscrição de quem chama num processo seletivo. As rotas do processo não recebem id de inscrição: o
/// titular, pelo CPF do token, resolve a ativa. Só a leitura do comprovante recebe o id da inscrição.
/// </summary>
[ApiController]
[Authorize]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "ASP.NET Core ControllerFeatureProvider só descobre controllers public; sem isso o MVC ignora a classe e nenhum endpoint é registrado.")]
public sealed class InscricoesController : ControllerBase
{
    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;

    public InscricoesController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
    }

    /// <summary>A inscrição do dono do token, com o <c>ETag</c> também no header, para o <c>If-Match</c> seguinte.</summary>
    [HttpGet("processos-seletivos/{id:guid}/inscricao")]
    [EndpointName("ObterInscricaoDoCandidato")]
    [VendorMediaType(Resource = "inscricao", Versions = [1])]
    [ProducesResponseType(typeof(InscricaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken)
    {
        Result<InscricaoDto> resultado = await _queryBus
            .Send(new ObterInscricaoQuery(id), cancellationToken)
            .ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }

        Response.Headers.ETag = resultado.Value!.ETag;
        return Ok(resultado.Value);
    }

    /// <summary>Os formulários apresentados da versão em que está a inscrição do dono do token: a divulgada, no rascunho, e a congelada no primeiro envio, depois dele.</summary>
    [HttpGet("processos-seletivos/{id:guid}/inscricao/formularios")]
    [EndpointName("ObterFormulariosDaInscricao")]
    [VendorMediaType(Resource = "formularios-inscricao", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<FormularioApresentadoDoProcessoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObterFormularios(Guid id, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<FormularioApresentadoDoProcessoDto>> resultado = await _queryBus
            .Send(new ObterFormulariosDaInscricaoQuery(id), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Avalia, sem gravar nada, as respostas que o dono do token tem na tela (ADR-0143): as
    /// modalidades em que ele concorre, os documentos que o edital exige dele em cada fase e o que falta
    /// responder, na versão em que está a inscrição (a divulgada, no rascunho; a congelada no primeiro envio, depois dele). <c>faseId</c> restringe os documentos a uma fase do
    /// cronograma dessa versão. É prévia: não recusa por restrição nem por obrigatoriedade, só pela forma
    /// do corpo.
    /// </summary>
    [HttpPost("processos-seletivos/{id:guid}/inscricao/avaliacoes")]
    [EndpointName("AvaliarRespostasDaInscricao")]
    [VendorMediaType(Resource = "avaliacao-da-inscricao", Versions = [1])]
    [ProducesResponseType(typeof(AvaliacaoDaInscricaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Avaliar(
        Guid id, [FromBody] AvaliacaoDaInscricaoRequest request, [FromQuery] Guid? faseId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<AvaliacaoDaInscricaoDto> resultado = await _queryBus
            .Send(new AvaliarInscricaoQuery(id, request, faseId), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Inicia a inscrição fixando a versão do formulário divulgada neste instante, ou devolve a
    /// que já existe para o mesmo CPF e processo — idempotente por construção (UNI-REQ-0023), não
    /// por <c>Idempotency-Key</c>.
    /// </summary>
    [HttpPost("processos-seletivos/{id:guid}/inscricao")]
    [EndpointName("IniciarInscricao")]
    [VendorMediaType(Resource = "inscricao", Versions = [1])]
    [ProducesResponseType(typeof(InscricaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Iniciar(Guid id, CancellationToken cancellationToken)
    {
        Result<InscricaoDto> resultado = await _commandBus
            .Send(new IniciarInscricaoCommand(id), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Salva o rascunho: validação estrutural, sem exigir obrigatórios — a validação completa é
    /// do envio. Exige <c>If-Match</c> com o <see cref="InscricaoDto.ETag"/> corrente.
    /// </summary>
    [HttpPut("processos-seletivos/{id:guid}/inscricao")]
    [EndpointName("SalvarRascunhoDaInscricao")]
    [VendorMediaType(Resource = "inscricao", Versions = [1])]
    [ProducesResponseType(typeof(InscricaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> SalvarRascunho(
        Guid id,
        [FromBody] InscricaoRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<PrecondicaoIfMatch> analise = IfMatchHeader.Analisar(ifMatch);
        if (analise.IsFailure)
        {
            return analise.ToActionResult(_mapper);
        }

        Result<InscricaoDto> resultado = await _commandBus
            .Send(new SalvarInscricaoCommand(id, request, analise.Value!), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Descarta o rascunho do dono do token: remove a inscrição e tudo que ela guarda, sem deixar dado
    /// pessoal sem finalidade. Exige <c>If-Match</c> com o <see cref="InscricaoDto.ETag"/> corrente. A
    /// inscrição já enviada não é descartada (422): sai pelo cancelamento. Iniciar a inscrição de novo
    /// cria um rascunho novo na versão atual do processo.
    /// </summary>
    [HttpDelete("processos-seletivos/{id:guid}/inscricao")]
    [EndpointName("DescartarInscricao")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> Descartar(
        Guid id,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        Result<PrecondicaoIfMatch> analise = IfMatchHeader.Analisar(ifMatch);
        if (analise.IsFailure)
        {
            return analise.ToActionResult(_mapper);
        }

        Result resultado = await _commandBus
            .Send(new DescartarRascunhoDaInscricaoCommand(id, analise.Value!), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>Descarta todas as correções pendentes da inscrição do titular.</summary>
    [HttpDelete("processos-seletivos/{id:guid}/inscricao/correcao-pendente")]
    [EndpointName("DescartarCorrecaoPendente")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DescartarCorrecaoPendente(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus.Send(new DescartarCorrecaoPendenteCommand(id), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Cancela a inscrição enviada do dono do token, com as inscrições abertas. O <c>motivo</c> é opcional
    /// (sem ele, grava "a pedido do candidato"). Exige <c>If-Match</c> com o <see cref="InscricaoDto.ETag"/>
    /// corrente e <c>Idempotency-Key</c> (ADR-0027). O rascunho não se cancela (422): sai pelo descarte.
    /// Depois do cancelamento, iniciar a inscrição cria outra, que recebe outro número no envio.
    /// </summary>
    [HttpPost("processos-seletivos/{id:guid}/inscricao/cancelamento")]
    [EndpointName("CancelarInscricao")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> Cancelar(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CancelamentoDaInscricaoRequest? request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        Result<PrecondicaoIfMatch> analise = IfMatchHeader.Analisar(ifMatch);
        if (analise.IsFailure)
        {
            return analise.ToActionResult(_mapper);
        }

        Result resultado = await _commandBus
            .Send(new CancelarInscricaoCommand(id, request?.Motivo, analise.Value!), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Envia ou corrige a inscrição: exige obrigatórios, restrições, impedimentos, grupos e termos
    /// — a validação completa do veredito de envio. Exige <c>If-Match</c> com o
    /// <see cref="InscricaoDto.ETag"/> corrente, e <c>Idempotency-Key</c> (ADR-0027): a repetição da
    /// mesma chave devolve o mesmo recibo, sem gerar outro comprovante nem outro número de inscrição. O recibo
    /// diz qual comprovante abrir, em <c>GET /inscricoes/{inscricaoId}/comprovantes/{numeroDoComprovante}</c>.
    /// </summary>
    [HttpPost("processos-seletivos/{id:guid}/inscricao/envio")]
    [EndpointName("EnviarInscricao")]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "recibo-da-inscricao", Versions = [1])]
    [ProducesResponseType(typeof(ReciboDaInscricaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> Submeter(
        Guid id,
        [FromBody] InscricaoRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<PrecondicaoIfMatch> analise = IfMatchHeader.Analisar(ifMatch);
        if (analise.IsFailure)
        {
            return analise.ToActionResult(_mapper);
        }

        Result<ReciboDaInscricaoDto> resultado = await _commandBus
            .Send(new SubmeterInscricaoCommand(id, request, analise.Value!), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// O comprovante número <paramref name="numero"/> de uma inscrição do dono do token, pelo id dela, pronto para exibir: o
    /// primeiro envio é o comprovante 1 e cada correção emite o próximo, append-only. O texto é o da versão do formulário em que a
    /// inscrição foi enviada. A inscrição cancelada não tem comprovante para exibir e responde 422. O id é o de
    /// <see cref="MinhaInscricaoDto.InscricaoId"/>. A resposta traz o CPF completo do dono e não se guarda em cache.
    /// </summary>
    [HttpGet("inscricoes/{inscricaoId:guid}/comprovantes/{numero:int}")]
    [EndpointName("ObterComprovanteDaInscricao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "comprovante-inscricao", Versions = [1])]
    [ProducesResponseType(typeof(ComprovanteDaInscricaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObterComprovanteDaInscricao(Guid inscricaoId, int numero, CancellationToken cancellationToken)
    {
        Result<ComprovanteDaInscricaoDto> resultado = await _queryBus
            .Send(new ObterComprovanteDaInscricaoQuery(inscricaoId, numero), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>As inscrições do dono do token em qualquer processo seletivo, com os cursos que escolheram.</summary>
    [HttpGet("minhas-inscricoes")]
    [EndpointName("ListarInscricoesDoCandidato")]
    [VendorMediaType(Resource = "minhas-inscricoes", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<MinhaInscricaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> MinhasInscricoes(CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<MinhaInscricaoDto>> resultado = await _queryBus
            .Send(new MinhasInscricoesQuery(), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }
}
