namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;

/// <summary>As bancas que o edital publicado declara no processo, para quem cuida delas.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/analises-com-bancas")]
[ResponseCache(NoStore = true)]
public sealed class AnalisesComBancasDoProcessoController(IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>Lista as análises com bancas de todas as fases e etapas do processo, só das unidades de quem consulta.</summary>
    /// <remarks>
    /// Vale a versão publicada vigente do edital, e não a retificação em curso. Entram também as análises cujas bancas não recebem
    /// convocados. Os identificadores das fases podem mudar entre versões. A resposta é 404 quando o processo não existe, não tem
    /// versão publicada ou não tem banca em unidade em que a pessoa consulta.
    /// </remarks>
    [HttpGet]
    [EndpointName("ListarAnalisesComBancasDoProcesso")]
    [VendorMediaType(Resource = "analises-com-bancas-do-processo", Versions = [1])]
    [ProducesResponseType(typeof(AnalisesComBancasDoProcessoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        Result<AnalisesComBancasDoProcessoDto> resultado = await consultas
            .Send(new ListarAnalisesComBancasDoProcessoQuery(processoSeletivoId), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }
}
