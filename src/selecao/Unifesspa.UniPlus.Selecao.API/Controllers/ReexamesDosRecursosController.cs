namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O reexame, pela análise documental, dos documentos que um recurso reenviou.</summary>
[ApiController]
[Authorize]
[EmiteEsperaEsgotadaPelaTrava]
[Route("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/etapas/{etapaId:guid}/bancas/{bancaId:guid}/reexames-de-recurso")]
public sealed class ReexamesDosRecursosController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Lista os recursos em que a pessoa reenviou documento que a banca não aceitou, com o número da inscrição e a situação do reexame.
    /// O recurso só aparece depois do fim do prazo dele.
    /// </summary>
    [HttpGet]
    [EndpointName("ListarReexamesDeRecursoDaBanca")]
    [ExigeAtoDaBancaDaEtapa(PermissaoSelecao.AvaliacoesAvaliar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "reexame-de-recurso-da-banca", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<ReexameNaListaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid faseId, Guid etapaId, Guid bancaId,
        [FromCursor("reexames-de-recurso-da-banca", "processoSeletivoId", "faseId", "etapaId", "bancaId", RequireUserBinding = true)] PageRequest page,
        [FromQuery(Name = "include_total")] bool incluirTotal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        PaginaPedida pagina = new(page.AfterSortKey, page.AfterId, page.Limit, page.Direction, incluirTotal);
        Result<ListaDeReexamesDaBanca> lista = await queryBus.Send(new ListarReexamesDaBancaQuery(
            processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), pagina), cancellationToken).ConfigureAwait(false);

        return lista.IsFailure
            ? lista.ToActionResult(mapper)
            : await this.OkPaginatedAsync(lista.Value!.Itens, lista.Value.Anterior, lista.Value.Proximo, page,
                total: lista.Value.Total, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Abre o que a banca reexamina num recurso, depois do fim do prazo dele: os documentos reenviados, o motivo de cada recusa, as
    /// conclusões já registradas e o que impede agora quem consulta de concluir.
    /// </summary>
    [HttpGet("{recursoId:guid}")]
    [EndpointName("ObterReexameDeRecurso")]
    [ExigeAtoDaBancaDaEtapa(PermissaoSelecao.AvaliacoesAvaliar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "reexame-de-recurso-aberto", Versions = [1])]
    [ProducesResponseType(typeof(ReexameAbertoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Obter(Guid processoSeletivoId, Guid recursoId, CancellationToken cancellationToken)
    {
        Result<ReexameAbertoDto> reexame = await queryBus.Send(new ObterReexameDoRecursoQuery(
            processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), recursoId), cancellationToken).ConfigureAwait(false);

        return reexame.IsSuccess ? Ok(reexame.Value!.ComCodigosPublicos(mapper)) : reexame.ToActionResult(mapper);
    }

    /// <summary>
    /// Emite o endereço temporário para abrir um arquivo reenviado no recurso. Só abre o arquivo verificado que o recurso reenviou
    /// para a banca, depois do fim do prazo. O endereço vale por 300 segundos: peça um novo a cada abertura e não o guarde. Cada
    /// abertura fica no registro de acessos. Com <c>forma=PARA_VER</c>, o navegador exibe PDF, JPEG e PNG e baixa os demais.
    /// </summary>
    [HttpGet("{recursoId:guid}/arquivos/{arquivoId:guid}/acesso")]
    [EndpointName("ObterAcessoAoArquivoDoReexame")]
    [ExigeAtoDaBancaDaEtapa(PermissaoSelecao.AvaliacoesAvaliar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "acesso-arquivo-da-avaliacao", Versions = [1])]
    [ProducesResponseType(typeof(AcessoArquivoDoCandidatoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ObterAcessoAoArquivo(Guid processoSeletivoId, Guid recursoId, Guid arquivoId,
        [FromQuery, AceitaCodigosDe<FormaDeEntregaDoArquivo>] string? forma, CancellationToken cancellationToken)
    {
        Result<FormaDeEntregaDoArquivo> entrega = FormaDeEntregaPedida.Ler(forma);
        if (entrega.IsFailure)
        {
            return entrega.ToActionResult(mapper);
        }

        Result<AcessoArquivoDoCandidatoDto> acesso = await queryBus.Send(new ObterAcessoAoArquivoDoReexameQuery(
            processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), recursoId, arquivoId, entrega.Value), cancellationToken)
            .ConfigureAwait(false);
        return acesso.IsSuccess ? Ok(acesso.Value) : acesso.ToActionResult(mapper);
    }

    /// <summary>Registra a conclusão de cada documento reenviado que a banca reexamina.</summary>
    /// <remarks>
    /// Vale depois do fim do prazo do recurso. Qualquer integrante em exercício conclui, e cada documento é concluído uma vez. O
    /// reexame não decide o recurso nem muda o resultado da pessoa.
    /// </remarks>
    [HttpPost("{recursoId:guid}/conclusao")]
    [EndpointName("ConcluirReexameDoRecurso")]
    [ExigeAtoDaBancaDaEtapa(PermissaoSelecao.AvaliacoesAvaliar)]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "reexame-de-recurso-concluido", Versions = [1])]
    [ProducesResponseType(typeof(ReexameConcluidoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Concluir([FromRoute] Guid processoSeletivoId, [FromRoute] Guid recursoId,
        [FromBody] ConcluirReexameDoRecursoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<ReexameConcluidoDto> concluido = await commandBus.Send(new ConcluirReexameDoRecursoCommand(
            processoSeletivoId, AtoDaBancaNaRequisicao.Ato(HttpContext), recursoId, request.ParaDecisoes()), cancellationToken)
            .ConfigureAwait(false);
        if (concluido.IsFailure)
        {
            return concluido.ToActionResult(mapper);
        }

        Response.Headers.CacheControl = "no-store";
        return StatusCode(StatusCodes.Status201Created, concluido.Value);
    }
}
