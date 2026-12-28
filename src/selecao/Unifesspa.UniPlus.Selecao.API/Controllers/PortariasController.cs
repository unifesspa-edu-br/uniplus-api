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
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As portarias que designam as pessoas das bancas do processo seletivo.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/portarias")]
[ResponseCache(NoStore = true)]
public sealed class PortariasController(ICommandBus comandos, IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    private const string DescricaoDaRevisaoLida = "A revisão da portaria, a enviar no If-Match da alteração.";
    private const string DescricaoDaRevisao = "A revisão da portaria depois da mudança, a enviar no If-Match da mudança seguinte.";

    /// <summary>Lista as portarias do processo que se aplicam a alguma análise que quem consulta alcança.</summary>
    /// <remarks>Não devolve dado pessoal. A quantidade de pessoas conta só as das análises alcançadas.</remarks>
    [HttpGet]
    [EndpointName("ListarPortarias")]
    [VendorMediaType(Resource = "portarias-de-designacao", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<PortariaNaListaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, [FromQuery] Guid? analiseId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<PortariaNaListaDto>> resultado = await consultas
            .Send(new ListarPortariasQuery(processoSeletivoId, analiseId), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// A portaria com as pessoas das análises que quem consulta alcança: contato, situação do termo e as bancas em que
    /// cada uma está. A leitura de cada pessoa fica registrada.
    /// </summary>
    [HttpGet("{portariaId:guid}")]
    [EndpointName("ObterPortaria")]
    [VendorMediaType(Resource = "portaria-de-designacao", Versions = [1])]
    [EmiteHeader("ETag", DescricaoDaRevisaoLida, Status = "200")]
    [ProducesResponseType(typeof(PortariaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Obter(Guid processoSeletivoId, Guid portariaId, CancellationToken cancellationToken)
    {
        Result<PortariaNaRevisao> resultado = await consultas
            .Send(new ObterPortariaQuery(processoSeletivoId, portariaId), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(mapper);
        }

        Response.Headers.ETag = resultado.Value!.Revisao.ETag;
        return Ok(resultado.Value.Portaria);
    }

    /// <summary>Cadastra uma portaria, ainda sem pessoas.</summary>
    /// <remarks>Exige a permissão de designar na unidade de cada análise informada.</remarks>
    [HttpPost]
    [EndpointName("CadastrarPortaria")]
    [VendorMediaType(Resource = "portaria-de-designacao", Versions = [1])]
    [Consumes("application/json")]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(typeof(PortariaCadastradaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Cadastrar(Guid processoSeletivoId, PortariaRequest pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<PortariaCadastradaDto> resultado = await comandos
            .Send(new CadastrarPortariaCommand(processoSeletivoId, pedido.ParaDados()), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? StatusCode(StatusCodes.Status201Created, resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>Altera o número, a data e as análises da portaria.</summary>
    /// <remarks>
    /// A alteração substitui a lista inteira de análises: análise omitida é análise retirada. Depois da primeira banca
    /// confirmada com a portaria, o número e a data não mudam.
    /// </remarks>
    [HttpPut("{portariaId:guid}")]
    [EndpointName("AlterarPortaria")]
    [VendorMediaType(Resource = "portaria-de-designacao", Versions = [1])]
    [Consumes("application/json")]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [PrecondicaoObrigatoria]
    [EmiteHeader("ETag", DescricaoDaRevisao, Status = "204")]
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
    public async Task<IActionResult> Alterar(
        Guid processoSeletivoId, Guid portariaId, PortariaRequest pedido,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<PrecondicaoIfMatch> precondicao = IfMatchHeader.Analisar(ifMatch);
        return precondicao.IsFailure
            ? precondicao.ToActionResult(mapper)
            : ComARevisao(await comandos.Send(
                new AlterarPortariaCommand(processoSeletivoId, portariaId, pedido.ParaDados(), precondicao.Value!), cancellationToken)
                .ConfigureAwait(false));
    }

    /// <summary>Abre o envio do PDF do termo assinado de uma pessoa.</summary>
    /// <remarks>
    /// O arquivo é enviado para o endereço devolvido com <c>Content-Type: application/pdf</c>, e o <c>ETag</c> da resposta
    /// do envio acompanha a inclusão da pessoa. Até 20 MB.
    /// </remarks>
    [HttpPost("{portariaId:guid}/termos")]
    [EndpointName("IniciarEnvioDoTermoDaBanca")]
    [VendorMediaType(Resource = "envio-do-termo-da-banca", Versions = [1])]
    [Consumes("application/json")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(EnvioDoTermoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> IniciarEnvioDoTermo(
        Guid processoSeletivoId, Guid portariaId, IniciarEnvioDoTermoRequest pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<EnvioDoTermoDto> resultado = await comandos
            .Send(new IniciarEnvioDoTermoCommand(processoSeletivoId, portariaId, pedido.TamanhoBytes), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? StatusCode(StatusCodes.Status201Created, resultado.Value) : resultado.ToActionResult(mapper);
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
