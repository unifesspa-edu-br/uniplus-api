namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using System.Globalization;

using Application.Commands.Convocacoes;
using Application.DTOs;
using Application.DTOs.Comprovantes;
using Application.Queries.Convocacoes;
using Application.Services.Convocacoes;

using Http;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As convocações de quem chama num processo seletivo e a habilitação de cada uma. A pessoa é resolvida pelo CPF e
/// pela conta do token.
/// </summary>
[ApiController]
[Authorize]
public sealed class ConvocacoesDaInscricaoController : ControllerBase
{
    private const string DescricaoDoRetryAfter = "Segundos que faltam para se aceitar um novo pedido de código.";

    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;

    public ConvocacoesDaInscricaoController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
    }

    /// <summary>
    /// As convocações da inscrição do dono do token, da chamada mais antiga à mais recente, com os formulários que cada
    /// uma pede e o prazo de envio de cada um. A lista é vazia para quem não foi convocado.
    /// </summary>
    [HttpGet("processos-seletivos/{id:guid}/inscricao/convocacoes")]
    [EndpointName("ListarConvocacoesDaInscricao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "convocacoes-da-inscricao", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<ConvocacaoDaInscricaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(Guid id, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ConvocacaoDaInscricaoDto>> resultado = await _queryBus
            .Send(new ListarConvocacoesDaInscricaoQuery(id), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess
            ? Ok(resultado.Value!.Select(convocacao => convocacao with
            {
                Formularios = [.. convocacao.Formularios.Select(formulario => formulario.ComCodigosPublicos(_mapper))],
            }))
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// O que as análises concluídas entregaram ao dono do token nesta convocação: os itens a reenviar, com o motivo e a
    /// situação de cada um, e os pareceres preliminares. As listas são vazias quando nada foi entregue.
    /// </summary>
    [HttpGet("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/pedidos-de-reenvio")]
    [EndpointName("ListarPedidosDeReenvioDaConvocacao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "pedidos-de-reenvio-da-convocacao", Versions = [1])]
    [ProducesResponseType(typeof(PedidosDeReenvioDaConvocacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ListarPedidosDeReenvio(Guid id, Guid convocacaoId, CancellationToken cancellationToken)
    {
        Result<PedidosDeReenvioDaConvocacaoDto> resultado = await _queryBus
            .Send(new ListarPedidosDeReenvioDaConvocacaoQuery(id, convocacaoId), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Um formulário que a convocação pede, na versão do edital fixada na chamada, com as respostas guardadas, os dados que
    /// ele usa sem perguntar e os documentos exigidos. Abrir não grava nada. O <c>ETag</c> devolvido vai em <c>If-Match</c>
    /// para guardar o rascunho.
    /// </summary>
    [HttpGet("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/formularios/{codigo}")]
    [EndpointName("ObterFormularioDaConvocacao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "formulario-da-convocacao", Versions = [1])]
    [ProducesResponseType(typeof(FormularioDaConvocacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObterFormulario(Guid id, Guid convocacaoId, string codigo, CancellationToken cancellationToken)
    {
        Result<FormularioDaConvocacaoDto> resultado = await _queryBus
            .Send(new ObterFormularioDaConvocacaoQuery(id, convocacaoId, codigo), cancellationToken)
            .ConfigureAwait(false);
        return Formulario(resultado);
    }

    /// <summary>
    /// Guarda, sem enviar, o que o dono do token preencheu de um formulário da convocação: aceito no prazo de envio e antes
    /// do primeiro envio do formulário, sem exigir obrigatórios. A resposta omitida fica como está guardada, a nula é retirada,
    /// o grupo enviado substitui a lista de pessoas e os aceites substituem os guardados. Exige <c>If-Match</c> com o
    /// <c>ETag</c> da abertura e devolve o formulário como ficou, com o <c>ETag</c> novo.
    /// </summary>
    [HttpPut("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/formularios/{codigo}")]
    [EndpointName("SalvarRascunhoDaConvocacao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "formulario-da-convocacao", Versions = [1])]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(FormularioDaConvocacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> SalvarRascunho(
        Guid id, Guid convocacaoId, string codigo, [FromBody] RascunhoDaConvocacaoRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<PrecondicaoIfMatch> precondicao = IfMatchHeader.Analisar(ifMatch);
        if (precondicao.IsFailure)
        {
            return precondicao.ToActionResult(_mapper);
        }

        return Formulario(await _commandBus
            .Send(new SalvarRascunhoDaConvocacaoCommand(id, new(convocacaoId, codigo), request, precondicao.Value!), cancellationToken)
            .ConfigureAwait(false));
    }

    /// <summary>
    /// Envia ou reenvia um formulário da convocação no prazo de envio e emite o comprovante, exigindo os obrigatórios e os
    /// documentos. As respostas e os grupos omitidos valem como estão guardados, e a resposta nula é retirada; os termos
    /// aceitos seguem outra regra: os do corpo substituem os guardados, e todos os termos aceitos precisam ir neste envio.
    /// Exige <c>If-Match</c> com o <c>ETag</c> da abertura e <c>Idempotency-Key</c>: a repetição da mesma chave devolve o
    /// mesmo recibo, sem emitir outro comprovante. O <c>ETag</c> novo vem no cabeçalho.
    /// </summary>
    [HttpPost("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/formularios/{codigo}/envio")]
    [EndpointName("EnviarFormularioDaConvocacao")]
    [EndpointSummary("Envia ou reenvia um formulário da convocação")]
    [EndpointDescription("Envia o formulário no prazo de envio e emite o comprovante. A resposta omitida vale como está guardada, e a nula é retirada. O grupo omitido vale como está guardado, e o enviado substitui a lista guardada. Com os termos é diferente: os do corpo substituem os guardados, e todos os termos aceitos precisam ir neste envio, mesmo os que já tinham sido aceitos no rascunho. Exige If-Match com o ETag da abertura e Idempotency-Key. Repetir a mesma chave devolve o mesmo recibo, sem emitir outro comprovante.")]
    [RequiresIdempotencyKey]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "recibo-da-convocacao", Versions = [1])]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(ReciboDaConvocacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> Enviar(
        Guid id, Guid convocacaoId, string codigo, [FromBody] RascunhoDaConvocacaoRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<PrecondicaoIfMatch> precondicao = IfMatchHeader.Analisar(ifMatch);
        if (precondicao.IsFailure)
        {
            return precondicao.ToActionResult(_mapper);
        }

        return Recibo(await _commandBus
            .Send(new EnviarFormularioDaConvocacaoCommand(id, new(convocacaoId, codigo), request, precondicao.Value!), cancellationToken)
            .ConfigureAwait(false));
    }

    /// <summary>
    /// Avalia, sem gravar nada, o que o dono do token tem na tela de um formulário da convocação: os documentos que o
    /// edital exige na fase da chamada, na modalidade em que a pessoa foi convocada. É prévia: não confere o prazo nem a
    /// obrigatoriedade.
    /// </summary>
    [HttpPost("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/formularios/{codigo}/avaliacoes")]
    [EndpointName("AvaliarFormularioDaConvocacao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "avaliacao-da-convocacao", Versions = [1])]
    [ProducesResponseType(typeof(DocumentosDaInscricaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Avaliar(
        Guid id, Guid convocacaoId, string codigo, [FromBody] AvaliacaoDaConvocacaoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<DocumentosDaInscricaoDto> resultado = await _queryBus
            .Send(new AvaliarFormularioDaConvocacaoQuery(id, convocacaoId, codigo, request), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Verifica no sistema acadêmico se o dono do token tem vínculo ativo de graduação na Unifesspa, quando algum documento da
    /// convocação depende disso. A resposta obtida é guardada e vale para a chamada inteira: o pedido repetido devolve a mesma,
    /// sem consultar de novo. Sem resposta do sistema acadêmico, a situação continua <c>PENDENTE</c> e o pedido pode ser refeito
    /// no prazo de envio. Não muda o <c>ETag</c> do formulário.
    /// </summary>
    [HttpPost("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/consulta-de-vinculo")]
    [EndpointName("VerificarVinculoNaConvocacao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "consulta-de-vinculo", Versions = [1])]
    [ProducesResponseType(typeof(ConsultaDeVinculoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> VerificarVinculo(Guid id, Guid convocacaoId, CancellationToken cancellationToken)
    {
        Result<ConsultaDeVinculoDto> resultado = await _commandBus
            .Send(new VerificarVinculoNaConvocacaoCommand(id, convocacaoId), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// O comprovante número <paramref name="numero"/> de um formulário enviado por uma convocação do dono do token, pronto
    /// para exibir: o primeiro envio é o comprovante 1 e cada reenvio emite o próximo. O texto é o da versão do edital fixada
    /// na chamada. A resposta traz o CPF completo do dono e não se guarda em cache.
    /// </summary>
    [HttpGet("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/formularios/{codigo}/comprovantes/{numero:int}")]
    [EndpointName("ObterComprovanteDaConvocacao")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "comprovante-da-convocacao", Versions = [1])]
    [ProducesResponseType(typeof(ComprovanteDaConvocacaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObterComprovante(
        Guid id, Guid convocacaoId, string codigo, int numero, CancellationToken cancellationToken)
    {
        Result<ComprovanteDaConvocacaoDto> resultado = await _queryBus
            .Send(new ObterComprovanteDaConvocacaoQuery(id, new(convocacaoId, codigo), numero), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Descarta os arquivos acrescentados e as retiradas que ainda não foram enviados, de um formulário que esta convocação
    /// enviou: os arquivos voltam ao que consta do último envio. Vale também depois do prazo de envio.
    /// </summary>
    [HttpDelete("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/formularios/{codigo}/correcao-pendente")]
    [EndpointName("DescartarCorrecaoPendenteDaConvocacao")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DescartarCorrecaoPendente(
        Guid id, Guid convocacaoId, string codigo, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new DescartarCorrecaoPendenteDaConvocacaoCommand(id, new(convocacaoId, codigo)), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>Envia ao endereço do Gmail informado o código que o confirma. Não usa <c>Idempotency-Key</c>.</summary>
    [HttpPost("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/formularios/{codigo}/confirmacao-do-email/codigo")]
    [EndpointName("PedirCodigoDeConfirmacaoDoEmail")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "confirmacao-do-email", Versions = [1])]
    [EmiteEsperaEsgotadaPelaTrava]
    [EmiteHeader("Retry-After", DescricaoDoRetryAfter, Status = "429", Inteiro = true)]
    [ProducesResponseType(typeof(ConfirmacaoDoEmailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> PedirCodigoDoEmail(
        Guid id, Guid convocacaoId, string codigo, [FromBody] PedirCodigoDoEmailRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<ConfirmacaoDoEmailDto> resposta = await _commandBus
            .Send(new PedirCodigoDoEmailCommand(id, new(convocacaoId, codigo), request), cancellationToken)
            .ConfigureAwait(false);
        return resposta.IsFailure && resposta.Errors[0].TempoRestante is { } tempoRestante
            ? Aguarde(tempoRestante)
            : Confirmacao(resposta);
    }

    // O prazo do intervalo e do limite vem no Result: o cabeçalho leva o prazo e o corpo não muda.
    private IActionResult Aguarde(TimeSpan tempoRestante)
    {
        Response.Headers.RetryAfter = PrazoDoRetryAfter.Segundos(tempoRestante).ToString(CultureInfo.InvariantCulture);
        return Result.Failure(ConfirmacaoDoEmailErrors.AguardeParaNovoCodigo()).ToActionResult(_mapper);
    }

    /// <summary>Confere o código digitado e confirma o endereço que o recebeu. Não usa <c>Idempotency-Key</c>.</summary>
    [HttpPost("processos-seletivos/{id:guid}/inscricao/convocacoes/{convocacaoId:guid}/formularios/{codigo}/confirmacao-do-email")]
    [EndpointName("ConfirmarEmailDaBanca")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "confirmacao-do-email", Versions = [1])]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(ConfirmacaoDoEmailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ConfirmarEmail(
        Guid id, Guid convocacaoId, string codigo, [FromBody] ConfirmarEmailRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Confirmacao(await _commandBus
            .Send(new ConfirmarEmailDaBancaCommand(id, new(convocacaoId, codigo), request), cancellationToken)
            .ConfigureAwait(false));
    }

    private IActionResult Confirmacao(Result<ConfirmacaoDoEmailDto> resultado) =>
        resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);

    private IActionResult Formulario(Result<FormularioDaConvocacaoDto> resultado)
    {
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }

        Response.Headers.ETag = resultado.Value!.ETag;
        return Ok(resultado.Value with { Resumo = resultado.Value.Resumo.ComCodigosPublicos(_mapper) });
    }

    private IActionResult Recibo(Result<EnvioRegistrado> resultado)
    {
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }

        EnvioRegistrado envio = resultado.Value!;
        Response.Headers.ETag = envio.Revisao.ETag;
        return Ok(new ReciboDaConvocacaoDto(
            envio.Revisao.ConvocacaoId, envio.Revisao.FormularioCodigo, envio.NumeroInscricao, envio.NumeroDoComprovante, envio.Instante));
    }
}
