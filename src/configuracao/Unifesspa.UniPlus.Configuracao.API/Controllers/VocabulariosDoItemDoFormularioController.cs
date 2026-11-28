namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Vocabulários do item do formulário.</summary>
[ApiController]
[Tags("Vocabularios")]
public sealed class VocabulariosDoItemDoFormularioController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Lista os tipos de campo do formulário com código e rótulo.</summary>
    [HttpGet("vocabularios/tipos-campo")]
    [EndpointName("ListarTiposDeCampo")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "tipo-campo", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<CodigoComRotulo<TipoDeCampo>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarTiposDeCampo(CancellationToken cancellationToken) =>
        Ok(await queryBus.Send(new ListarTiposDeCampoQuery(), cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// Lista os tipos de restrição de valor que o administrador declara, com código e rótulo. Com o tipo de campo,
    /// lista só os que cabem nele.
    /// </summary>
    /// <param name="tipoDeCampo">Código do tipo de campo; ausente ou vazio lista todos os tipos declaráveis.</param>
    /// <param name="cancellationToken">Cancelamento da requisição.</param>
    [HttpGet("vocabularios/tipos-restricao-valor")]
    [EndpointName("ListarTiposRestricaoValor")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "tipo-restricao-valor", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<CodigoComRotulo<TipoRestricaoValor>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ListarTiposRestricaoValor(
        [FromQuery, AceitaCodigosDe<TipoDeCampo>] string? tipoDeCampo,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<CodigoComRotulo<TipoRestricaoValor>>> resultado = await queryBus
            .Send(new ListarTiposRestricaoValorQuery(tipoDeCampo), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }
}
