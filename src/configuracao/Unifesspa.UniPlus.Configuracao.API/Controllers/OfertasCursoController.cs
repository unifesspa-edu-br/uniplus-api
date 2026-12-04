namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.OfertasCurso;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Endpoints públicos de leitura (<c>GET /api/configuracao/ofertas-curso</c>,
/// <c>GET /api/configuracao/ofertas-curso/{id}</c>) e endpoints admin
/// (<c>POST/PUT/DELETE /api/configuracao/admin/ofertas-curso</c>) restritos à
/// permissão de manutenção (story #588, issue #749, ADR-0066).
/// </summary>
[ApiController]
[Authorize]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "ASP.NET Core ControllerFeatureProvider só descobre controllers public.")]
public sealed class OfertasCursoController : ControllerBase
{
    private const string ResourceTag = "ofertas-curso";

    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;
    private readonly IResourceLinksBuilder<OfertaCursoDto> _linksBuilder;

    public OfertasCursoController(
        ICommandBus commandBus,
        IQueryBus queryBus,
        IDomainErrorMapper mapper,
        IResourceLinksBuilder<OfertaCursoDto> linksBuilder)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
        _linksBuilder = linksBuilder;
    }

    /// <summary>
    /// Lista as ofertas de curso ativas em ordem alfabética pelo nome do curso
    /// ofertado, paginadas por cursor opaco bidirecional (ADR-0026 + ADR-0089 +
    /// ADR-0094). A ordem vale para a coleção inteira, não para cada página
    /// isoladamente. Navegação via header <c>Link</c>; cada item carrega seu
    /// <c>_links.self</c> (ADR-0029). Aceita o filtro opcional (issue #755)
    /// <c>cursoId</c>, que restringe às ofertas vivas de um curso específico — a
    /// UI conta/pagina ofertas de um curso sob demanda sem varrer todo o acervo.
    /// O filtro viaja como query param e combina com o cursor: o cliente
    /// reanexa-o a cada página ao seguir o <c>cursor</c> do header <c>Link</c>.
    /// <para>Aceita <c>include_total</c> (issue #1511), que responde o total em
    /// <c>X-Total-Count</c>. O total exato é opt-in <b>por endpoint</b>, e não
    /// capacidade automática de toda listagem (ADR-0026): a preocupação de custo
    /// que originou a regra — <c>COUNT(*)</c> linear sobre dezenas de milhares de
    /// linhas — não alcança um cadastro de Configuração, que vive na casa das
    /// centenas. Numa coleção que cresce sem teto, a adoção é decisão a defender,
    /// não default a herdar deste endpoint.</para>
    /// </summary>
    [HttpGet("ofertas-curso")]
    [EndpointName("ListarOfertasDeCurso")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "oferta-curso", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<OfertaCursoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity, Description = "Texto pesquisado com mais de 200 caracteres, sem contar os espaços das pontas (uniplus.consulta.busca_muito_longa), ou outro parâmetro de consulta inválido.")]
    public async Task<IActionResult> Listar(
        [FromCursor(ResourceTag)] PageRequest page,
        [FromQuery(Name = "cursoId")] Guid? cursoId,
        [FromQuery(Name = BuscaPedida.NomeDoParametro)]
        [Description("Texto pesquisado. Insensível a caixa e a acentuação. Até 200 caracteres, sem contar os espaços das pontas.")]
        string? q,
        [FromQuery(Name = "sort")]
        [Description(
            "Campos de ordenação separados por vírgula, na ordem de prioridade; '-' prefixa o "
            + "campo decrescente. Exemplo: sort=cursoNome,-programaDeOferta. Campos aceitos: cursoNome, cursoCodigo, unidadeOfertanteSigla, programaDeOferta, formatoPedagogico, regimeDeFuncionamento, regimeDeTurno, criadoEm. "
            + "Sem o parâmetro, vale a ordem alfabética padrão.")]
        string? sort,
        [FromQuery(Name = "include_total")]
        [Description(
            "Inclui o total de registros no header X-Total-Count. O total é contado sobre a mesma "
            + "consulta que produziu a página — filtros e busca inclusive —, nunca sobre a tabela "
            + "inteira. Ausente ou false, nenhum header de total é emitido.")]
        bool includeTotal = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (!SortExpressionParser.TentarLer(sort, out IReadOnlyList<SortField> ordenacao, out SortExpressionError erro))
        {
            return erro.ParaResposta(_mapper);
        }

        Result<ListarOfertasCursoResult> resultado = await _queryBus.Send(new ListarOfertasCursoQuery(
                ordenacao, q, page.AfterSortKey, page.AfterId, page.Limit, page.Direction, cursoId, includeTotal),
                cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess
            ? await MontarPaginaAsync(resultado.Value!, page, cancellationToken).ConfigureAwait(false)
            : resultado.ToActionResult(_mapper);
    }

    private async Task<IActionResult> MontarPaginaAsync(
        ListarOfertasCursoResult resultado, PageRequest page, CancellationToken cancellationToken)
    {
        OfertaCursoDto[] comLinks =
            [.. resultado.Items.Select(o => o with { Links = _linksBuilder.Build(o) })];

        return await this.OkPaginatedAsync(
            comLinks, resultado.Anterior, resultado.Proximo,
            page, total: resultado.Total,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Obtém uma oferta de curso pelo Id. Quando inexistente, responde 404 com o código de erro de não encontrado.</summary>
    [HttpGet("ofertas-curso/{id:guid}")]
    [EndpointName("ObterOfertaDeCurso")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "oferta-curso", Versions = [1])]
    [ProducesResponseType(typeof(OfertaCursoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken cancellationToken)
    {
        Result<OfertaCursoDto> resultado = await _queryBus
            .Send(new ObterOfertaCursoPorIdQuery(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value! with { Links = _linksBuilder.Build(resultado.Value!) })
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Cria uma nova oferta de curso, congelando a unidade ofertante por
    /// snapshot-copy (ADR-0061). Exige a permissão de manutenção.
    /// Idempotency-Key obrigatório (ADR-0027).
    /// </summary>
    [HttpPost("admin/ofertas-curso")]
    [EndpointName("CadastrarOfertaDeCurso")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.OfertasCursoManter, ResourceTipo = ResourceTiposConfiguracao.OfertaCurso)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Criar(
        [FromBody] CriarOfertaCursoCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<Guid> resultado = await _commandBus
            .Send(command, cancellationToken)
            .ConfigureAwait(false);

        return resultado.ToCreatedResult(this, nameof(ObterPorId), _mapper);
    }

    /// <summary>
    /// Atualiza os atributos regulatórios editáveis de uma oferta de curso.
    /// Curso, local e unidade ofertante são imutáveis (mudá-los é outra oferta).
    /// Exige a permissão de manutenção.
    /// </summary>
    [HttpPut("admin/ofertas-curso/{id:guid}")]
    [EndpointName("AlterarOfertaDeCurso")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.OfertasCursoManter, ResourceTipo = ResourceTiposConfiguracao.OfertaCurso)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Atualizar(
        Guid id,
        [FromBody] AtualizarOfertaCursoCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (this.ConferirIdDaRota(id, command.Id, _mapper) is { } divergente)
        {
            return divergente;
        }

        Result resultado = await _commandBus
            .Send(command, cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Remove uma oferta de curso. Recusa (409) quando algum processo seletivo não excluído
    /// cita a oferta na distribuição de vagas: a identidade da oferta decide no processo
    /// (ADR-0061, emenda de 2026-12-04).
    /// </summary>
    [HttpDelete("admin/ofertas-curso/{id:guid}")]
    [EndpointName("ExcluirOfertaDeCurso")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.OfertasCursoManter, ResourceTipo = ResourceTiposConfiguracao.OfertaCurso)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remover(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new RemoverOfertaCursoCommand(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }
}
