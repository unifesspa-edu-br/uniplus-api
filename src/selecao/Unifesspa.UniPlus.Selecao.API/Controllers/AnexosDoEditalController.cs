namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.Commands.DocumentosAPublicar;
using Application.Permissoes;
using Application.Queries.DocumentosAPublicar;

using Authorization;

using Contracts.Requests;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;

[ApiController]
[Route("processos-seletivos/{processoSeletivoId:guid}/edital/anexos")]
[Authorize]
[ExigePermissaoNoProcesso(PermissaoSelecao.ProcessosPublicar, ParametroDaRota = RotaDoProcesso.ParametroAninhado)]
public sealed class AnexosDoEditalController(ICommandBus comandos, IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    [HttpGet]
    [EndpointName("ListarAnexosDoEdital")]
    [VendorMediaType(Resource = "anexo-do-edital", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<AnexoDoEditalDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        Result<AnexosDoEditalResult> resultado = await consultas.Send(new ListarAnexosDoEditalQuery(processoSeletivoId), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value!.Items) : resultado.ToActionResult(mapper);
    }

    [HttpPut]
    [EmiteEsperaEsgotadaPelaTrava]
    [EndpointName("DefinirAnexosDoEdital")]
    [ProducesResponseType(typeof(IEnumerable<AnexoDoEditalDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Definir(Guid processoSeletivoId, [FromBody] DefinirAnexosDoEditalRequest pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<AnexosDoEditalResult> resultado = await comandos.Send(new DefinirAnexosDoEditalCommand(processoSeletivoId, MapeamentoDoAto.ParaAnexos(pedido.Anexos)!), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value!.Items) : resultado.ToActionResult(mapper);
    }
}

public sealed record DefinirAnexosDoEditalRequest(IReadOnlyList<AnexoDoEditalRequest> Anexos);
