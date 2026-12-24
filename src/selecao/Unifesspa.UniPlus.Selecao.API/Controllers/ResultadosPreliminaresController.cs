namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ResultadoDaChamada;

/// <summary>
/// O resultado preliminar consolidado por chamada, para quem publica os documentos da fase na unidade que a conduz. Quem não tem a
/// permissão recebe o mesmo 404 do resultado que não existe.
/// </summary>
[ApiController]
[Authorize]
[Tags("Resultados preliminares")]
public sealed class ResultadosPreliminaresController(IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    private const string RotaDoResultado =
        "processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/chamadas/{chamadaId:guid}/produtos/{produtoId:guid}/resultado-preliminar";

    /// <summary>
    /// Lista os resultados preliminares do processo, um por chamada e produto, só das fases em que a pessoa pode publicar, na ordem das
    /// fases e do número da chamada. A lista vem vazia quando nenhuma chamada dessas fases tem resultado preliminar consolidado.
    /// </summary>
    [HttpGet("processos-seletivos/{processoSeletivoId:guid}/resultados-preliminares")]
    [EndpointName("ListarResultadosPreliminares")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ExigePermissaoEmAlgumaFase(PermissaoSelecao.DocumentosDaFasePublicar)]
    [VendorMediaType(Resource = "resultados-preliminares-do-processo", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<ResultadoPreliminarDaChamadaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>> resultado = await consultas
            .Send(new ListarResultadosPreliminaresQuery(processoSeletivoId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Mostra o que se confere antes de publicar o resultado de uma chamada: as avaliações de cada banca, quantas pessoas não concluíram o envio e o
    /// prazo de recurso que a publicação abriria. Não traz nenhum dado de pessoa. Tudo segue a versão do edital que a chamada fixou, e o
    /// produto é o dessa versão.
    /// </summary>
    [HttpGet(RotaDoResultado)]
    [EndpointName("ObterResultadoPreliminarDaChamada")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ExigePermissaoNaFase(PermissaoSelecao.DocumentosDaFasePublicar)]
    [VendorMediaType(Resource = "resultado-preliminar-da-chamada", Versions = [1])]
    [ProducesResponseType(typeof(ConferenciaDoResultadoPreliminarDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Obter(
        Guid processoSeletivoId, Guid faseId, Guid chamadaId, Guid produtoId, CancellationToken cancellationToken)
    {
        Result<ConferenciaDoResultadoPreliminarDto> resultado = await consultas
            .Send(new ObterResultadoPreliminarDaChamadaQuery(processoSeletivoId, faseId, chamadaId, produtoId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }
}
