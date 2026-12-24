namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>As pessoas de um curso num cálculo da classificação registrado para um item do edital.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/produtos-previstos/{produtoId:guid}/calculos-da-classificacao/{calculoId:guid}/cursos/{ofertaCursoOrigemId:guid}/pessoas")]
public sealed class PessoasDoCalculoDaClassificacaoController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Lista as pessoas do curso no cálculo pedido, que pode não ser o mais recente: primeiro pela posição no curso, depois as eliminadas,
    /// pelo número da inscrição. Com a situação LISTA_DE_ESPERA e uma modalidade, a ordem é a da colocação nessa modalidade.
    /// </summary>
    /// <remarks>
    /// O nome só vem para quem pode consultar dados identificadores. A situação, as modalidades, a vaga, as colocações na lista de espera
    /// e o desempate só vêm para quem pode consultar dados sensíveis. O campo que a conta não pode ver não vem na resposta.
    /// </remarks>
    [HttpGet]
    [EndpointName("ListarPessoasDoCalculoDaClassificacao")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.ClassificacaoConsultar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "pessoa-do-calculo-da-classificacao", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<PessoaDoCalculoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Listar(Guid processoSeletivoId, Guid calculoId, Guid ofertaCursoOrigemId,
        [FromCursor("pessoas-do-calculo-da-classificacao", "processoSeletivoId", "produtoId", "calculoId", "ofertaCursoOrigemId")] PageRequest page,
        [FromQuery] PedidoDasPessoasDoCalculo pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(page);
        Result<SituacaoNoCurso?> situacao = SituacaoPedidaNoCurso.Ler(pedido.Situacao);
        if (situacao.IsFailure) return situacao.ToActionResult(mapper);
        Result<PaginaDasPessoasDoCalculo> resultado = await queryBus.Send(new ListarPessoasDoCalculoQuery(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext), new(calculoId, ofertaCursoOrigemId),
            new(situacao.Value, pedido.Modalidade, pedido.Remanejadas), new(page.AfterId, page.AfterSortKey, page.Limit, page.Direction)),
            cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } pagina
            ? await this.OkPaginatedAsync(pagina.Itens, pagina.Anterior, pagina.Proximo, page,
                pedido.IncluirTotal ? pagina.Total : null, cancellationToken).ConfigureAwait(false)
            : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Detalha uma pessoa do curso no cálculo pedido: o mesmo que a lista traz dela, mais as edições do ENEM que o cálculo comparou.
    /// </summary>
    /// <remarks>
    /// Os campos que dependem de permissão são os da lista, e o que a conta não pode ver não vem na resposta. As edições vêm para quem pode
    /// consultar a classificação.
    /// </remarks>
    [HttpGet("{inscricaoId:guid}")]
    [EndpointName("ObterPessoaDoCalculoDaClassificacao")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.ClassificacaoConsultar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "detalhe-da-pessoa-do-calculo-da-classificacao", Versions = [1])]
    [ProducesResponseType(typeof(DetalheDaPessoaDoCalculoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Obter(
        Guid processoSeletivoId, Guid calculoId, Guid ofertaCursoOrigemId, Guid inscricaoId, CancellationToken cancellationToken)
    {
        Result<DetalheDaPessoaDoCalculoDto> resultado = await queryBus.Send(new ObterPessoaDoCalculoQuery(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext), new(calculoId, ofertaCursoOrigemId), inscricaoId),
            cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } pessoa ? Ok(pessoa) : resultado.ToActionResult(mapper);
    }
}
