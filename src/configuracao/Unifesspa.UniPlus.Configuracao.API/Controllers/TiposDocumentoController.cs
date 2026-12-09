namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using System.ComponentModel;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDocumento;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Application.Queries.TiposDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Endpoints públicos de leitura (<c>GET /api/configuracao/tipos-documento</c>,
/// <c>GET /api/configuracao/tipos-documento/{id}</c>) e endpoints admin
/// (<c>POST/PUT/DELETE /api/configuracao/admin/tipos-documento</c>) restritos à
/// permissão de manutenção (UNI-REQ-0013).
/// </summary>
[ApiController]
[Authorize]
public sealed class TiposDocumentoController : ControllerBase
{
    private const string ResourceTag = "tipos-documento";

    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;
    private readonly IResourceLinksBuilder<TipoDocumentoDto> _linksBuilder;
    private readonly ITitularesDaPermissao _titulares;

    public TiposDocumentoController(
        ICommandBus commandBus,
        IQueryBus queryBus,
        IDomainErrorMapper mapper,
        IResourceLinksBuilder<TipoDocumentoDto> linksBuilder,
        ITitularesDaPermissao titulares)
    {
        _titulares = titulares;
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
        _linksBuilder = linksBuilder;
    }

    /// <summary>
    /// Lista os tipos de documento ativos, paginados por cursor opaco bidirecional
    /// (ADR-0026 + ADR-0089). Navegação via header <c>Link</c>; cada item carrega
    /// seu <c>_links.self</c> (ADR-0029).
    /// </summary>
    [HttpGet("tipos-documento")]
    [EndpointName("ListarTiposDeDocumento")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "tipo-documento", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<TipoDocumentoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity, Description = "Texto pesquisado com mais de 200 caracteres, sem contar os espaços das pontas (uniplus.consulta.busca_muito_longa), código de categoria malformado (uniplus.configuracao.tipo_documento.categoria_formato_invalido) ou outro parâmetro de consulta inválido.")]
    public async Task<IActionResult> Listar(
        [FromCursor(ResourceTag)] PageRequest page,
        [FromQuery(Name = BuscaPedida.NomeDoParametro)]
        [Description("Busca no código ou nome, sem diferenciar maiúsculas e acentos. Até 200 caracteres, sem contar espaços nas pontas.")]
        string? q,
        [FromQuery(Name = "categoria")]
        [Description("Código exato da categoria gravada no tipo; não precisa existir no cadastro de categorias.")]
        string? categoria,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        Result<ListarTiposDocumentoResult> resultado = await _queryBus
            .Send(new ListarTiposDocumentoQuery(q, categoria, page.AfterSortKey, page.AfterId, page.Limit, page.Direction), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess
            ? await MontarPaginaAsync(resultado.Value!, page, cancellationToken).ConfigureAwait(false)
            : resultado.ToActionResult(_mapper);
    }

    private async Task<IActionResult> MontarPaginaAsync(
        ListarTiposDocumentoResult resultado, PageRequest page, CancellationToken cancellationToken)
    {
        TipoDocumentoDto[] comLinks = [.. resultado.Items.Select(t => t with { Links = _linksBuilder.Build(t) })];
        return await this.OkPaginatedAsync(
            comLinks, resultado.Anterior, resultado.Proximo, page,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Obtém um tipo de documento pelo Id. Responde 404 com o código do cadastro não encontrado quando inexistente.</summary>
    [HttpGet("tipos-documento/{id:guid}")]
    [EndpointName("ObterTipoDeDocumento")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "tipo-documento", Versions = [1])]
    [ProducesResponseType(typeof(TipoDocumentoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken cancellationToken)
    {
        Result<TipoDocumentoDto> resultado = await _queryBus
            .Send(new ObterTipoDocumentoPorIdQuery(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value! with { Links = _linksBuilder.Build(resultado.Value!) })
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>Cria um novo tipo de documento. Exige a permissão de manutenção. Idempotency-Key obrigatório (ADR-0027).</summary>
    [HttpPost("admin/tipos-documento")]
    [EndpointName("CadastrarTipoDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.TiposDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.TipoDocumento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Criar(
        [FromBody] CriarTipoDocumentoCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<Guid> resultado = await _commandBus.Send(command, cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess
            ? CreatedAtAction(nameof(ObterPorId), new { id = resultado.Value }, resultado.Value)
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>Atualiza um tipo de documento existente. Exige a permissão de manutenção.</summary>
    [HttpPut("admin/tipos-documento/{id:guid}")]
    [EndpointName("AlterarTipoDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.TiposDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.TipoDocumento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Atualizar(
        Guid id,
        [FromBody] AtualizarTipoDocumentoCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (this.ConferirIdDaRota(id, command.Id, _mapper) is { } divergente)
        {
            return divergente;
        }

        Result resultado = await _commandBus.Send(command, cancellationToken).ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Aceita a classificação que o Representante do controlador recomendou no ajuste do tipo: ele fica aprovado com ela,
    /// sem nova solicitação, e os Representantes do controlador são avisados. Exige a permissão de manutenção.
    /// </summary>
    [HttpPost("admin/tipos-documento/{id:guid}/aceite-da-recomendacao")]
    [EndpointName("AceitarRecomendacaoDaProtecaoDoTipoDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.TiposDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.TipoDocumento)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AceitarRecomendacao(Guid id, CancellationToken cancellationToken)
    {
        // Os destinatários do aviso vêm do módulo Autorização e são lidos antes do handler, que fica num único DbContext.
        IReadOnlyList<string> destinatarios = await _titulares
            .ListarEmailsAsync(PermissaoConfiguracao.ProtecaoDoCatalogoAprovar.Codigo, cancellationToken)
            .ConfigureAwait(false);

        Result resultado = await _commandBus
            .Send(new AceitarRecomendacaoDoTipoDocumentoCommand(id, destinatarios), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Todos os atos registrados da proteção de dados do tipo — solicitação, decisão e aceite —, em ordem cronológica, com o nome de quem agiu. O tipo de documento não tem permissão de consulta administrativa (a leitura é pública), então exige a permissão de manutenção ou a de consultar a proteção de dados do catálogo. A leitura é registrada antes da resposta; sem o registro, é recusada com 503.
    /// </summary>
    [HttpGet("admin/tipos-documento/{id:guid}/protecao/atos")]
    [EndpointName("ListarAtosDaProtecaoDoTipoDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(
        PermissaoConfiguracao.TiposDocumentoManter,
        ResourceTipo = ResourceTiposConfiguracao.TipoDocumento,
        OuPermissao = PermissaoConfiguracao.ProtecaoDoCatalogoConsultar)]
    [VendorMediaType(Resource = "protecao-do-catalogo-ato", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<AtoDaProtecaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListarAtosDaProtecao(Guid id, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AtoDaProtecaoDto>> resultado = await _queryBus
            .Send(new ListarAtosDoItemDaProtecaoQuery(CadastroDaProtecaoDoCatalogo.TipoDocumento, id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Todas as manifestações técnicas sobre a proteção de dados do tipo de documento, de todos os ciclos, com o texto, o nome
    /// de quem se manifestou e a situação de cada uma: vigente, substituída ou encerrada (UNI-REQ-0374). Quem mantém o cadastro de tipos de documento as lê sem poder se manifestar nem decidir; o Gestor de proteção de dados, pela permissão de consultar a proteção de dados.
    /// A leitura é registrada antes da resposta conforme a classe da permissão que a autorizou; sem o registro, é
    /// recusada com 503.
    /// </summary>
    [HttpGet("admin/tipos-documento/{id:guid}/protecao/manifestacoes")]
    [EndpointName("ListarManifestacoesDaProtecaoDoTipoDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(
        PermissaoConfiguracao.TiposDocumentoManter,
        ResourceTipo = ResourceTiposConfiguracao.TipoDocumento,
        OuPermissao = PermissaoConfiguracao.ProtecaoDoCatalogoConsultar)]
    [VendorMediaType(Resource = "protecao-do-catalogo-manifestacao", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<ManifestacaoDaProtecaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListarManifestacoesDaProtecao(Guid id, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ManifestacaoDaProtecaoDto>> resultado = await _queryBus
            .Send(new ListarManifestacoesDoItemDaProtecaoQuery(CadastroDaProtecaoDoCatalogo.TipoDocumento, id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>Remove um tipo de documento, salvo quando citado por processo seletivo. Exige a permissão de manutenção.</summary>
    [HttpDelete("admin/tipos-documento/{id:guid}")]
    [EndpointName("ExcluirTipoDeDocumento")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.TiposDocumentoManter, ResourceTipo = ResourceTiposConfiguracao.TipoDocumento)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remover(Guid id, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new RemoverTipoDocumentoCommand(id), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

}
