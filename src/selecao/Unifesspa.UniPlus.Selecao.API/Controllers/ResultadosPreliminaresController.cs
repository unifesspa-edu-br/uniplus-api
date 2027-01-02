namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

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
    /// prazo de recurso que a publicação abriria e, depois de publicado, o ato e o prazo aberto. Das pessoas convocadas saem só quantidades.
    /// Tudo segue a versão do edital que a chamada fixou, e o produto é o dessa versão.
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

        return resultado.IsSuccess ? Ok(resultado.Value!.ComCodigosPublicos(mapper)) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Lista, em páginas por cursor, as pessoas convocadas na chamada, na ordem do número de inscrição, com a participação e as análises de
    /// cada uma. Cada campo só vem para quem tem a permissão da classe dele na unidade que conduz a fase: o número de inscrição pede a de
    /// dados internos, e a participação e as análises, a de dados sensíveis. Cada pessoa exibida fica no registro de acessos.
    /// </summary>
    [HttpGet(RotaDoResultado + "/pessoas")]
    [EndpointName("ListarPessoasDoResultadoPreliminar")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ExigePermissaoNaFase(PermissaoSelecao.DocumentosDaFasePublicar)]
    [VendorMediaType(Resource = "pessoas-do-resultado-preliminar", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<PessoaDoResultadoPreliminarDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListarPessoas(
        Guid processoSeletivoId, Guid faseId, Guid chamadaId, Guid produtoId,
        [FromCursor("pessoas-do-resultado-preliminar", "processoSeletivoId", "faseId", "chamadaId", "produtoId")] PageRequest page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        Result<PaginaDePessoasDoResultadoDto> resultado = await consultas
            .Send(new ListarPessoasDoResultadoPreliminarQuery(processoSeletivoId, faseId, chamadaId, produtoId,
                new PontoDaPagina(page.AfterSortKey, page.AfterId, page.Limit, page.Direction)), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? await this.OkPaginatedAsync(resultado.Value!.Itens, resultado.Value.Anterior, resultado.Value.Proximo, page, cancellationToken: cancellationToken)
                .ConfigureAwait(false)
            : resultado.ToActionResult(mapper);
    }
}
