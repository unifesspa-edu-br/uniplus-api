namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Endpoints públicos de leitura do catálogo <c>dados_do_candidato</c> — o catálogo de dados do candidato
/// (UNI-REQ-0077, UNI-REQ-0143, ADR-0136) —, e a manutenção pelo administrador do cadastro de dados, com a permissão de
/// manter: cadastro de dado declarado e de derivado por regra, edição de nome e descrição, definição, regras padrão
/// do derivado, desativação e reativação. Os valores de domínio e a proteção de dados do dado têm controller próprio.
/// </summary>
[ApiController]
[Authorize]
[Tags("DadosCandidato")]
public sealed class DadosCandidatoController : ControllerBase
{
    private const string ResourceTagAdmin = "admin-dados-candidato";

    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;

    public DadosCandidatoController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
    }

    /// <summary>
    /// Lista o catálogo de dados do candidato, ordenado por código, cada dado com os operadores que uma condição
    /// pode usar sobre ele. É de baixo volume, portanto não paginado; a manutenção tem lista própria, paginada e
    /// filtrável.
    /// </summary>
    [HttpGet("dados-candidato")]
    [EndpointName("ListarDadosDoCandidato")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "dado-candidato", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<DadoDoCatalogoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken)
    {
        ListarDadosCandidatoResult resultado = await _queryBus
            .Send(new ListarDadosCandidatoQuery(), cancellationToken)
            .ConfigureAwait(false);

        return Ok(resultado.Itens);
    }

    /// <summary>
    /// Obtém um dado pela sua chave natural — o código (ex.: <c>COR_RACA</c>).
    /// Quando o código não existe no vocabulário, responde 404 com o código de erro de dado do candidato não encontrado.
    /// </summary>
    [HttpGet("dados-candidato/{codigo}")]
    [EndpointName("ObterDadoDoCandidato")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "dado-candidato", Versions = [1])]
    [ProducesResponseType(typeof(DadoDoCatalogoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterPorCodigo(string codigo, CancellationToken cancellationToken)
    {
        Result<DadoDoCatalogoDto> resultado = await _queryBus
            .Send(new ObterDadoCandidatoPorCodigoQuery(codigo), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>Lista de manutenção, paginada, com filtro opcional por origem e por estado ativo.</summary>
    [HttpGet("admin/dados-candidato")]
    [EndpointName("ListarDadosDoCandidatoParaManutencao")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.DadosCandidatoConsultar, ResourceTipo = ResourceTiposConfiguracao.DadoCandidato)]
    [VendorMediaType(Resource = "dado-candidato", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<DadoDeManutencaoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ListarParaManutencao(
        [FromCursor(ResourceTagAdmin)] PageRequest page,
        [FromQuery, AceitaCodigosDe<OrigemDado>] string? origem = null,
        [FromQuery] bool? ativo = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        Result<ListarDadosCandidatoParaManutencaoResult> resultado = await _queryBus.Send(
            new ListarDadosCandidatoParaManutencaoQuery(page.AfterSortKey, page.AfterId, page.Limit, page.Direction, origem, ativo), cancellationToken)
            .ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }

        return await this.OkPaginatedAsync(
            resultado.Value!.Items, resultado.Value.Anterior, resultado.Value.Proximo, page, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>O dado para manutenção, ativo ou desativado. Quando inexistente, responde 404 com o código de erro de dado do candidato não encontrado.</summary>
    [HttpGet("admin/dados-candidato/{id:guid}")]
    [EndpointName("ObterDadoDoCandidatoParaManutencao")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.DadosCandidatoConsultar, ResourceTipo = ResourceTiposConfiguracao.DadoCandidato)]
    [VendorMediaType(Resource = "dado-candidato", Versions = [1])]
    [ProducesResponseType(typeof(DadoDeManutencaoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterParaManutencao(Guid id, CancellationToken cancellationToken)
    {
        Result<DadoDeManutencaoDto> resultado = await _queryBus.Send(new ObterDadoCandidatoParaManutencaoQuery(id), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Cadastra um dado declarado. O código é imutável e nunca reutilizado; o vínculo ao campo de
    /// formulário é gerado a partir dele.
    /// </summary>
    [HttpPost("admin/dados-candidato")]
    [EndpointName("CadastrarDadoDoCandidato")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.DadosCandidatoManter, ResourceTipo = ResourceTiposConfiguracao.DadoCandidato)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Criar([FromBody] CriarDadoCandidatoCommand command, CancellationToken cancellationToken)
    {
        Result<Guid> resultado = await _commandBus.Send(command, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? CreatedAtAction(nameof(ObterParaManutencao), new { id = resultado.Value }, resultado.Value)
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Cadastra um dado derivado por regra, booleano ou categórico. As regras padrão são definidas
    /// depois, quando o categórico já tem os valores que elas contribuem.
    /// </summary>
    [HttpPost("admin/dados-candidato/derivados")]
    [EndpointName("CadastrarDadoCalculado")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.DadosCandidatoManter, ResourceTipo = ResourceTiposConfiguracao.DadoCandidato)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CriarDerivado([FromBody] CriarDadoDerivadoCommand command, CancellationToken cancellationToken)
    {
        Result<Guid> resultado = await _commandBus.Send(command, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? CreatedAtAction(nameof(ObterParaManutencao), new { id = resultado.Value }, resultado.Value)
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Cadastra um agregado sobre grupo repetível: o dado do candidato que resume o que os membros
    /// responderam no dado de membro informado.
    /// </summary>
    [HttpPost("admin/dados-candidato/agregados")]
    [EndpointName("CadastrarResumoDoGrupo")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.DadosCandidatoManter, ResourceTipo = ResourceTiposConfiguracao.DadoCandidato)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CriarAgregado([FromBody] CriarDadoAgregadoCommand command, CancellationToken cancellationToken)
    {
        Result<Guid> resultado = await _commandBus.Send(command, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? CreatedAtAction(nameof(ObterParaManutencao), new { id = resultado.Value }, resultado.Value)
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Substitui as regras padrão do derivado por regra, que o processo copia como ponto de partida.
    /// Lista vazia remove as regras.
    /// </summary>
    [HttpPut("admin/dados-candidato/{id:guid}/regras-padrao")]
    [EndpointName("DefinirRegrasPadraoDoDadoCalculado")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.DadosCandidatoManter, ResourceTipo = ResourceTiposConfiguracao.DadoCandidato)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> DefinirRegrasPadrao(Guid id, [FromBody] RegrasPadraoInput request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Enviar(new DefinirRegrasPadraoCommand(id, request.Regras), cancellationToken);
    }

    /// <summary>
    /// Altera os eixos do dado que o administrador do cadastro cadastrou — domínio, cardinalidade, fonte dos
    /// valores, formato, escopo, ponto de resolução e proteção de dados —, no subconjunto que o tipo
    /// dele aceita. Código, origem e vínculo não mudam. A alteração que deixaria de valer uma regra
    /// padrão, um agregado, um modelo de formulário ou a regra de uma modalidade é recusada, com a
    /// lista do que deixaria de valer. A versão publicada de um processo não muda.
    /// </summary>
    /// <remarks>
    /// O corpo é plano e cada campo vem da <c>definicao</c> da resposta do dado: <c>dominio</c>, <c>cardinalidade</c>,
    /// <c>formato</c> e <c>escopo</c> têm o mesmo nome; <c>fonteValores</c> é <c>definicao.valores.fonte</c>;
    /// <c>pontoResolucao</c> é <c>definicao.resolucao.pontoResolucao</c>; <c>classificacaoProtecao</c>,
    /// <c>finalidadeTratamento</c> e <c>hipoteseLegal</c> são <c>definicao.protecao.classificacao</c>,
    /// <c>definicao.protecao.finalidade</c> e <c>definicao.protecao.hipoteseLegal</c>.
    /// </remarks>
    [HttpPut("admin/dados-candidato/{id:guid}/definicao")]
    [EndpointName("AlterarDefinicaoDoDadoDoCandidato")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.DadosCandidatoManter, ResourceTipo = ResourceTiposConfiguracao.DadoCandidato)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> AlterarDefinicao(Guid id, [FromBody] DefinicaoDoDadoInput request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Enviar(new AlterarDefinicaoDoDadoCandidatoCommand(id, request), cancellationToken);
    }

    /// <summary>
    /// Edita o nome, a descrição e o componente de exibição; os eixos têm a alteração própria, em <c>/definicao</c>.
    /// O corpo tem os campos do <c>descritivo</c> da resposta do dado.
    /// </summary>
    [HttpPut("admin/dados-candidato/{id:guid}")]
    [EndpointName("AlterarDadoDoCandidato")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.DadosCandidatoManter, ResourceTipo = ResourceTiposConfiguracao.DadoCandidato)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> Atualizar(Guid id, [FromBody] DescritivoDoDadoInput request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Enviar(new AtualizarDadoCandidatoCommand(id, request.Nome, request.Descricao, request.ComponenteExibicao), cancellationToken);
    }

    /// <summary>Reativa o dado cadastrado pelo administrador do cadastro, que volta a aceitar vínculos novos.</summary>
    [HttpPost("admin/dados-candidato/{id:guid}/ativacao")]
    [EndpointName("ReativarDadoDoCandidato")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.DadosCandidatoManter, ResourceTipo = ResourceTiposConfiguracao.DadoCandidato)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> Reativar(Guid id, CancellationToken cancellationToken) =>
        Enviar(new ReativarDadoCandidatoCommand(id), cancellationToken);

    /// <summary>
    /// Desativa o dado cadastrado pelo administrador do cadastro: vínculos novos são recusados, e o processo que já o usa
    /// continua com ele. O dado não é apagado.
    /// </summary>
    [HttpDelete("admin/dados-candidato/{id:guid}")]
    [EndpointName("DesativarDadoDoCandidato")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.DadosCandidatoManter, ResourceTipo = ResourceTiposConfiguracao.DadoCandidato)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> Desativar(Guid id, CancellationToken cancellationToken) =>
        Enviar(new DesativarDadoCandidatoCommand(id), cancellationToken);

    private async Task<IActionResult> Enviar(ICommand<Result> command, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus.Send(command, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }
}
