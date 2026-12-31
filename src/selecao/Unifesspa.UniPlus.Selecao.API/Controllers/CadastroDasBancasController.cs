namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O cadastro das bancas de cada análise, que a unidade mantém sem retificar o edital.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}")]
[ResponseCache(NoStore = true)]
public sealed class CadastroDasBancasController(ICommandBus comandos, IDomainErrorMapper mapper) : ControllerBase
{
    private const string DescricaoDaRevisaoDoCadastro = "A revisão do cadastro da banca depois da mudança, a enviar no If-Match da mudança seguinte.";
    private const string DescricaoDaRevisaoDosParametros = "A revisão dos parâmetros da entrevista depois da mudança, a enviar no If-Match da mudança seguinte.";

    /// <summary>Cadastra outra banca numa análise da fase, com as regras que o edital publica para ela.</summary>
    /// <remarks>
    /// A banca nova segue as regras da primeira banca que o edital declara para a análise. As pessoas copiadas de outra banca ficam por
    /// confirmar: cada banca é confirmada à parte, e cada pessoa assina o termo da sua designação.
    /// </remarks>
    [HttpPost("bancas/{bancaDeclaradaId:guid}/bancas-cadastradas")]
    [EndpointName("CadastrarBancaDaFase")]
    [VendorMediaType(Resource = "banca-cadastrada", Versions = [1])]
    [Consumes("application/json")]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(BancaCadastradaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> CadastrarNaFase(
        Guid processoSeletivoId, Guid faseId, Guid bancaDeclaradaId, CadastrarBancaRequest pedido, CancellationToken cancellationToken) =>
        CadastrarAsync(new(processoSeletivoId, faseId, null, bancaDeclaradaId), pedido, cancellationToken);

    /// <summary>Cadastra outra banca numa análise da etapa, com as regras que o edital publica para ela.</summary>
    /// <remarks>As mesmas regras da análise da fase.</remarks>
    [HttpPost("etapas/{etapaId:guid}/bancas/{bancaDeclaradaId:guid}/bancas-cadastradas")]
    [EndpointName("CadastrarBancaDaEtapa")]
    [VendorMediaType(Resource = "banca-cadastrada", Versions = [1])]
    [Consumes("application/json")]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(BancaCadastradaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> CadastrarNaEtapa(
        Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaDeclaradaId, CadastrarBancaRequest pedido, CancellationToken cancellationToken) =>
        CadastrarAsync(new(processoSeletivoId, faseId, etapaId, bancaDeclaradaId), pedido, cancellationToken);

    /// <summary>Substitui o nome, o local e os períodos de trabalho de uma banca da fase, a partir da revisão lida.</summary>
    /// <remarks>
    /// Vale para a banca do edital e para a que a unidade cadastrou. O local e os períodos que não vêm no pedido são apagados. A revisão
    /// está em <c>etag</c>, na lista das análises com bancas. O curinga <c>*</c> é recusado como ausência do cabeçalho.
    /// </remarks>
    [HttpPut("bancas/{bancaId:guid}/cadastro")]
    [EndpointName("AlterarCadastroDaBancaDaFase")]
    [VendorMediaType(Resource = "cadastro-da-banca", Versions = [1])]
    [Consumes("application/json")]
    [PrecondicaoObrigatoria]
    [EmiteHeader("ETag", DescricaoDaRevisaoDoCadastro, Status = "204")]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> AlterarNaFase(
        Guid processoSeletivoId, Guid faseId, Guid bancaId, AlterarCadastroDaBancaRequest pedido,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        AlterarAsync(new(processoSeletivoId, faseId, null, bancaId), pedido, ifMatch, cancellationToken);

    /// <summary>Substitui o nome, o local e os períodos de trabalho de uma banca da etapa, a partir da revisão lida.</summary>
    /// <remarks>As mesmas regras da análise da fase.</remarks>
    [HttpPut("etapas/{etapaId:guid}/bancas/{bancaId:guid}/cadastro")]
    [EndpointName("AlterarCadastroDaBancaDaEtapa")]
    [VendorMediaType(Resource = "cadastro-da-banca", Versions = [1])]
    [Consumes("application/json")]
    [PrecondicaoObrigatoria]
    [EmiteHeader("ETag", DescricaoDaRevisaoDoCadastro, Status = "204")]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> AlterarNaEtapa(
        Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, AlterarCadastroDaBancaRequest pedido,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        AlterarAsync(new(processoSeletivoId, faseId, etapaId, bancaId), pedido, ifMatch, cancellationToken);

    /// <summary>Substitui os parâmetros das entrevistas de uma análise da fase, a partir da revisão lida.</summary>
    /// <remarks>
    /// Os parâmetros são a duração, a tolerância de atraso da pessoa candidata, a da banca e a antecedência mínima do aviso, em
    /// horas inteiras. As tolerâncias e a antecedência que não vêm no pedido são apagadas. Esses parâmetros valem para as próximas marcações.
    /// A escolha da gravação da discussão é apagada quando não vem no pedido; sem ela, a discussão é gravada. A mudança vale para as
    /// discussões que ainda não começaram, inclusive as já marcadas. A entrevista é sempre gravada. A
    /// revisão está em <c>etagDosParametrosDaEntrevista</c>, na lista das análises com bancas, e é <c>"0"</c> na primeira definição.
    /// Repetir os parâmetros em vigor não cria registro novo.
    /// </remarks>
    [HttpPut("bancas/{bancaDeclaradaId:guid}/parametros-da-entrevista")]
    [EndpointName("DefinirParametrosDaEntrevistaDaFase")]
    [VendorMediaType(Resource = "parametros-da-entrevista", Versions = [1])]
    [Consumes("application/json")]
    [PrecondicaoObrigatoria]
    [EmiteHeader("ETag", DescricaoDaRevisaoDosParametros, Status = "204")]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> DefinirParametrosNaFase(
        Guid processoSeletivoId, Guid faseId, Guid bancaDeclaradaId, DefinirParametrosDaEntrevistaRequest pedido,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        DefinirParametrosAsync(new(processoSeletivoId, faseId, null, bancaDeclaradaId), pedido, ifMatch, cancellationToken);

    /// <summary>Substitui os parâmetros das entrevistas de uma análise da etapa, a partir da revisão lida.</summary>
    /// <remarks>
    /// A escolha da gravação da discussão é apagada quando não vem no pedido; sem ela, a discussão é gravada. A mudança vale para as
    /// discussões que ainda não começaram, inclusive as já marcadas. A entrevista é sempre gravada. Os outros parâmetros valem para
    /// as próximas marcações. As demais regras são as mesmas da análise da fase.
    /// </remarks>
    [HttpPut("etapas/{etapaId:guid}/bancas/{bancaDeclaradaId:guid}/parametros-da-entrevista")]
    [EndpointName("DefinirParametrosDaEntrevistaDaEtapa")]
    [VendorMediaType(Resource = "parametros-da-entrevista", Versions = [1])]
    [Consumes("application/json")]
    [PrecondicaoObrigatoria]
    [EmiteHeader("ETag", DescricaoDaRevisaoDosParametros, Status = "204")]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> DefinirParametrosNaEtapa(
        Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaDeclaradaId, DefinirParametrosDaEntrevistaRequest pedido,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        DefinirParametrosAsync(new(processoSeletivoId, faseId, etapaId, bancaDeclaradaId), pedido, ifMatch, cancellationToken);

    /// <summary>Encerra uma banca da fase, que deixa de receber pessoas e de aceitar mudança.</summary>
    /// <remarks>
    /// Vale para a banca do edital e para a que a unidade cadastrou. É recusado enquanto a banca tem pessoa sem resultado, julgamento
    /// de recurso sem decisão ou reexame de recurso sem conclusão.
    /// </remarks>
    [HttpPost("bancas/{bancaId:guid}/encerramento")]
    [EndpointName("EncerrarBancaDaFase")]
    [VendorMediaType(Resource = "encerramento-da-banca", Versions = [1])]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> EncerrarNaFase(
        Guid processoSeletivoId, Guid faseId, Guid bancaId, CancellationToken cancellationToken) =>
        EncerrarAsync(new(processoSeletivoId, faseId, null, bancaId), cancellationToken);

    /// <summary>Encerra uma banca da etapa, que deixa de receber pessoas e de aceitar mudança.</summary>
    /// <remarks>As mesmas regras da análise da fase.</remarks>
    [HttpPost("etapas/{etapaId:guid}/bancas/{bancaId:guid}/encerramento")]
    [EndpointName("EncerrarBancaDaEtapa")]
    [VendorMediaType(Resource = "encerramento-da-banca", Versions = [1])]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> EncerrarNaEtapa(
        Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        EncerrarAsync(new(processoSeletivoId, faseId, etapaId, bancaId), cancellationToken);

    private async Task<IActionResult> CadastrarAsync(LugarDaAnalise lugar, CadastrarBancaRequest pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<BancaCadastradaDto> resultado = await comandos
            .Send(new CadastrarBancaCommand(lugar, pedido.ParaDados(), pedido.CopiarComposicaoDe), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? StatusCode(StatusCodes.Status201Created, resultado.Value) : resultado.ToActionResult(mapper);
    }

    private async Task<IActionResult> AlterarAsync(
        BancaNoLugar banca, AlterarCadastroDaBancaRequest pedido, string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<PrecondicaoIfMatch> precondicao = IfMatchHeader.Analisar(ifMatch);
        return precondicao.IsFailure
            ? precondicao.ToActionResult(mapper)
            : ComARevisao(await comandos.Send(
                new AlterarCadastroDaBancaCommand(banca, pedido.ParaDados(), precondicao.Value!), cancellationToken).ConfigureAwait(false));
    }

    private async Task<IActionResult> DefinirParametrosAsync(
        LugarDaAnalise lugar, DefinirParametrosDaEntrevistaRequest pedido, string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<PrecondicaoIfMatch> precondicao = IfMatchHeader.Analisar(ifMatch);
        return precondicao.IsFailure
            ? precondicao.ToActionResult(mapper)
            : ComARevisao(await comandos.Send(
                new DefinirParametrosDaEntrevistaCommand(
                    lugar, pedido.DuracaoEmMinutos, pedido.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos, pedido.ToleranciaDeAtrasoDaBancaEmMinutos,
                    pedido.AntecedenciaMinimaDeAvisoEmHoras, pedido.DiscussaoGravada, precondicao.Value!),
                cancellationToken).ConfigureAwait(false));
    }

    private async Task<IActionResult> EncerrarAsync(BancaNoLugar banca, CancellationToken cancellationToken)
    {
        Result resultado = await comandos.Send(new EncerrarBancaCommand(banca), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }

    private IActionResult ComARevisao(Result<RevisaoDoRegistro> resultado)
    {
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(mapper);
        }

        Response.Headers.ETag = resultado.Value!.ETag;
        return NoContent();
    }
}
