namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.API.Contracts.Requests;
using Unifesspa.UniPlus.Configuracao.API.Http;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Queries.Assinantes;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O convite de aceite do papel de assinante (ADR-0193), aberto pela própria pessoa autenticada. Não usa permissão do
/// catálogo e nunca concede acesso: a identidade vem do token (emissor, <c>sub</c> e CPF da conta) e a referência vem no
/// corpo, para não entrar nos registros de requisição. Toda recusa de consulta e de aceite que não depende do dado
/// informado pela pessoa é uma só resposta, e nenhuma resposta é guardada em cache.
/// </summary>
[ApiController]
[Authorize]
[Route("convites-de-assinante")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
public sealed class ConvitesDeAssinanteController(ICommandBus commands, IQueryBus queries, IUserContext usuario, IDomainErrorMapper mapper) : ControllerBase
{
    private const string DescricaoDoSelo = "A revisão do aceite que a resposta mostra, para o If-Match do aceite.";

    /// <summary>Mostra à pessoa o nome, a unidade e a revisão que ela vai confirmar; o <c>ETag</c> é a revisão do aceite.</summary>
    [HttpPost("consulta")]
    [EndpointName("ConsultarConviteDeAssinante")]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [EmiteHeader("Cache-Control", "Sempre no-store: a resposta mostra dado de quem foi convidado.")]
    [ProducesResponseType(typeof(ConviteDeAssinanteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, Description = DescricoesDasRecusasDeAssinantes.CorpoIlegivel)]
    public async Task<IActionResult> Consultar([FromBody] ReferenciaDoConviteRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Result<ConviteDeAssinanteDto> resultado = await queries.Send(
            new ConsultarConviteDeAssinanteQuery(ReferenciaDe(request), usuario.Cpf, usuario.Issuer, usuario.UserId), cancellationToken).ConfigureAwait(false);
        if (resultado.Value is not { } convite)
        {
            return resultado.ToActionResult(mapper);
        }

        Response.Headers.ETag = PrecondicaoDoCadastroDeAssinantes.Selo(convite.RevisaoDoAceite);
        return Ok(convite);
    }

    /// <summary>
    /// Confirma o aceite da revisão que a pessoa viu (<c>If-Match</c>). Referência desconhecida, CPF diferente, cadastro
    /// inativo, aceite sem pendência, repetição e conta diferente da vinculada recebem a mesma resposta; a revisão
    /// divergente (412) só chega a quem passou por todas elas. O cabeçalho ausente (428) ou malformado (400) também só é
    /// recusado depois dessa conferência.
    /// </summary>
    [HttpPost("aceite")]
    [EndpointName("ConfirmarAceiteDeAssinante")]
    [PrecondicaoObrigatoria(StatusDaVersaoFraca = StatusCodes.Status400BadRequest)]
    [EmiteHeader("Cache-Control", "Sempre no-store.", Status = "204")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, Description = DescricoesDasRecusasDeAssinantes.CorpoOuVersaoRecusados)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, Description = DescricoesDasRecusasDeAssinantes.GravacaoSimultanea)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> Confirmar(
        [FromBody] ReferenciaDoConviteRequest request, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Result resultado = await commands.Send(
            new ConfirmarAceiteDeAssinanteCommand(ReferenciaDe(request), usuario.Cpf, usuario.Issuer, usuario.UserId, PrecondicaoDoCadastroDeAssinantes.Ler(Request.Headers.IfMatch)), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }

    private static Guid ReferenciaDe(ReferenciaDoConviteRequest? request) => request?.Referencia ?? Guid.Empty;
}
