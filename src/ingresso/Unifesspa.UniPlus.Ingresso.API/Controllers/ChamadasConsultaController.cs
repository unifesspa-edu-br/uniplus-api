namespace Unifesspa.UniPlus.Ingresso.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Ingresso.API.Authorization;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// As chamadas publicadas, na visão da unidade que conduz a fase. A permissão vale nessa unidade, e quem não a tem
/// recebe o mesmo 404 da fase que não existe. Nenhuma resposta traz nome, CPF ou documento.
/// </summary>
[ApiController]
[Authorize]
[Tags("Chamadas")]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/chamadas")]
public sealed class ChamadasConsultaController(IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    private const string CursorDosConvocados = "convocacoes-da-chamada";

    /// <summary>Lista as chamadas da fase, por número, com o período de envio atual e o total de convocados.</summary>
    [HttpGet]
    [EndpointName("ListarChamadas")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ExigePermissaoNaFase(PermissaoIngresso.ChamadasConsultar)]
    [VendorMediaType(Resource = "chamada-da-fase", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<ChamadaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Listar(
        Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ChamadaDto>> resultado = await consultas
            .Send(new ListarChamadasQuery(processoSeletivoId, faseId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>Consulta uma chamada da fase, com os adiamentos do fim do envio.</summary>
    [HttpGet("{chamadaId:guid}")]
    [EndpointName("ObterChamada")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ExigePermissaoNaFase(PermissaoIngresso.ChamadasConsultar)]
    [VendorMediaType(Resource = "chamada-detalhada", Versions = [1])]
    [ProducesResponseType(typeof(ChamadaDetalhadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Obter(
        Guid processoSeletivoId, Guid faseId, Guid chamadaId, CancellationToken cancellationToken)
    {
        Result<ChamadaDetalhadaDto> resultado = await consultas
            .Send(new ObterChamadaQuery(processoSeletivoId, faseId, chamadaId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Lista, em páginas por cursor, os convocados da chamada pelo número da inscrição, na ordem do curso, da modalidade
    /// e da posição. Cada inscrição exibida fica no registro de acessos.
    /// </summary>
    [HttpGet("{chamadaId:guid}/convocacoes")]
    [EndpointName("ListarConvocacoesDaChamada")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ExigePermissaoNaFase(PermissaoIngresso.ConvocacoesConsultar)]
    [VendorMediaType(Resource = "convocacao-da-chamada", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<ConvocacaoDaChamadaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListarConvocacoes(
        Guid processoSeletivoId,
        Guid faseId,
        Guid chamadaId,
        [FromCursor(CursorDosConvocados, "processoSeletivoId", "faseId", "chamadaId")] PageRequest page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        Result<PaginaDeConvocacoesDto> resultado = await consultas
            .Send(
                new ListarConvocacoesDaChamadaQuery(
                    processoSeletivoId, faseId, chamadaId, page.AfterSortKey, page.AfterId, page.Limit, page.Direction),
                cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? await ResponderAsync(resultado.Value!, page, cancellationToken).ConfigureAwait(false)
            : resultado.ToActionResult(mapper);
    }

    private Task<IActionResult> ResponderAsync(PaginaDeConvocacoesDto pagina, PageRequest page, CancellationToken cancellationToken) =>
        this.OkPaginatedAsync(pagina.Itens, pagina.Anterior, pagina.Proximo, page, cancellationToken: cancellationToken);
}
