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

/// <summary>As pessoas que constam na portaria.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/portarias/{portariaId:guid}/pessoas")]
[ResponseCache(NoStore = true)]
public sealed class PessoasDaPortariaController(ICommandBus comandos, IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Inclui a pessoa na portaria, pelo CPF, com o contato e o termo assinado.</summary>
    /// <remarks>
    /// Exige conta com e-mail institucional e o termo assinado, enviado agora ou já verificado em outra portaria do processo.
    /// Todas as recusas corrigíveis saem juntas. A busca pelo CPF conta no limite de consultas por hora de quem pede.
    /// </remarks>
    [HttpPost]
    [EndpointName("IncluirPessoaNaPortaria")]
    [VendorMediaType(Resource = "pessoa-da-portaria", Versions = [1])]
    [Consumes("application/json")]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [EmiteHeader("Retry-After", ConsultaDeContaHttp.DescricaoDoRetryAfter, Status = "429", Inteiro = true)]
    [ProducesResponseType(typeof(PessoaIncluidaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> Incluir(
        Guid processoSeletivoId, Guid portariaId, IncluirPessoaNaPortariaRequest pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        IncluirPessoaNaPortariaCommand comando = new(processoSeletivoId, portariaId, pedido.ParaPedido());

        return ConsultaDeContaHttp.ComOLimiteAsync(this, () => EnviarAsync(comando, cancellationToken), mapper);
    }

    /// <summary>Dá outro arquivo à pessoa cujo termo falta ou foi recusado.</summary>
    [HttpPut("{pessoaId:guid}/termo")]
    [EndpointName("TrocarTermoDaPessoaDaPortaria")]
    [Consumes("application/json")]
    [RequiresIdempotencyKey]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> TrocarTermo(
        Guid processoSeletivoId, Guid portariaId, Guid pessoaId, TermoEnviadoRequest pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result resultado = await comandos.Send(
            new TrocarTermoDaPessoaCommand(processoSeletivoId, portariaId, pessoaId, new(pedido.Id, pedido.ETag)), cancellationToken)
            .ConfigureAwait(false);
        return SemConteudo(resultado);
    }

    /// <summary>Altera o telefone e o e-mail de contato da pessoa, para todas as portarias dela no processo.</summary>
    [HttpPut("{pessoaId:guid}/contato")]
    [EndpointName("AlterarContatoDaPessoaDaPortaria")]
    [Consumes("application/json")]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AlterarContato(
        Guid processoSeletivoId, Guid portariaId, Guid pessoaId, ContatoDaPessoaRequest pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result resultado = await comandos.Send(
            new AlterarContatoDaPessoaCommand(processoSeletivoId, portariaId, pessoaId, pedido.Telefone, pedido.Email), cancellationToken)
            .ConfigureAwait(false);
        return SemConteudo(resultado);
    }

    /// <summary>Atualiza o e-mail institucional da pessoa pelo CPF; o endereço não volta na resposta.</summary>
    [HttpPut("{pessoaId:guid}/email-institucional")]
    [EndpointName("AtualizarEmailInstitucionalDaPessoaDaPortaria")]
    [Consumes("application/json")]
    [EmiteEsperaEsgotadaPelaTrava]
    [EmiteHeader("Retry-After", ConsultaDeContaHttp.DescricaoDoRetryAfter, Status = "429", Inteiro = true)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> AtualizarEmailInstitucional(
        Guid processoSeletivoId, Guid portariaId, Guid pessoaId, AtualizarEmailInstitucionalRequest pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        AtualizarEmailInstitucionalDaPessoaCommand comando = new(processoSeletivoId, portariaId, pessoaId, pedido.Cpf);
        return ConsultaDeContaHttp.ComOLimiteAsync(this, async () =>
            SemConteudo(await comandos.Send(comando, cancellationToken).ConfigureAwait(false)), mapper);
    }

    /// <summary>Devolve o endereço de leitura do termo verificado, por poucos minutos.</summary>
    /// <remarks>Exige também a permissão de consultar documento sensível. A leitura fica registrada.</remarks>
    [HttpGet("{pessoaId:guid}/termo")]
    [EndpointName("ObterTermoDaPessoaDaPortaria")]
    [VendorMediaType(Resource = "termo-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(EnderecoDoTermoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ObterTermo(
        Guid processoSeletivoId, Guid portariaId, Guid pessoaId, CancellationToken cancellationToken)
    {
        Result<EnderecoDoTermoDto> resultado = await consultas
            .Send(new ObterTermoDaPessoaQuery(processoSeletivoId, portariaId, pessoaId), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Retira a pessoa da portaria. Quem nunca foi designado por ela é apagado; os demais ficam com a marca de retirada.
    /// Quem está em banca não encerrada não sai.
    /// </summary>
    [HttpDelete("{pessoaId:guid}")]
    [EndpointName("RetirarPessoaDaPortaria")]
    [EmiteEsperaEsgotadaPelaTrava]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Retirar(
        Guid processoSeletivoId, Guid portariaId, Guid pessoaId, CancellationToken cancellationToken)
    {
        Result resultado = await comandos.Send(
            new RetirarPessoaDaPortariaCommand(processoSeletivoId, portariaId, pessoaId), cancellationToken)
            .ConfigureAwait(false);
        return SemConteudo(resultado);
    }

    private IActionResult SemConteudo(Result resultado) => resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);

    private async Task<IActionResult> EnviarAsync(IncluirPessoaNaPortariaCommand comando, CancellationToken cancellationToken)
    {
        Result<PessoaIncluidaDto> resultado = await comandos.Send(comando, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? StatusCode(StatusCodes.Status201Created, resultado.Value) : resultado.ToActionResult(mapper);
    }
}
