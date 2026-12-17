namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.TurmasDeIngresso;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Turmas de ingresso de uma oferta de curso (ADR-0066, Emenda 2). A consulta é pública, como a leitura da oferta
/// (ADR-0151); o cadastro, a alteração e a exclusão exigem a permissão de manutenção das ofertas, conferida antes de qualquer
/// leitura das turmas. A oferta e a turma vão só no endereço, nunca no corpo.
/// </summary>
[ApiController]
[Authorize]
public sealed class TurmasDeIngressoController : ControllerBase
{
    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;
    private readonly IResourceLinksBuilder<TurmaDeIngressoDto> _linksBuilder;

    public TurmasDeIngressoController(
        ICommandBus commandBus,
        IQueryBus queryBus,
        IDomainErrorMapper mapper,
        IResourceLinksBuilder<TurmaDeIngressoDto> linksBuilder)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
        _linksBuilder = linksBuilder;
    }

    /// <summary>
    /// Lista as turmas de ingresso da oferta, sem paginação, em ordem de ano de ingresso e número. Cada item carrega o seu
    /// <c>_links.self</c> (ADR-0029). Oferta inexistente ou excluída responde 404.
    /// </summary>
    [HttpGet("ofertas-curso/{ofertaId:guid}/turmas")]
    [EndpointName("ListarTurmasDeIngresso")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "turma-de-ingresso", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<TurmaDeIngressoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(Guid ofertaId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<TurmaDeIngressoDto>> resultado = await _queryBus
            .Send(new ListarTurmasDeIngressoQuery(ofertaId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value!.Select(turma => turma with { Links = _linksBuilder.Build(turma) }).ToArray())
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>Obtém uma turma de ingresso. Oferta inexistente ou excluída, e turma inexistente ou de outra oferta, respondem 404.</summary>
    [HttpGet("ofertas-curso/{ofertaId:guid}/turmas/{turmaId:guid}")]
    [EndpointName("ObterTurmaDeIngresso")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "turma-de-ingresso", Versions = [1])]
    [ProducesResponseType(typeof(TurmaDeIngressoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> ObterPorId(Guid ofertaId, Guid turmaId, CancellationToken cancellationToken)
    {
        Result<TurmaDeIngressoDto> resultado = await _queryBus
            .Send(new ObterTurmaDeIngressoPorIdQuery(ofertaId, turmaId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? Ok(resultado.Value! with { Links = _linksBuilder.Build(resultado.Value!) })
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>
    /// Cadastra uma turma de ingresso na oferta. As recusas de campo e as conferências contra as outras turmas da oferta
    /// voltam juntas, na ordem da tabela. Idempotency-Key obrigatório (ADR-0027).
    /// </summary>
    [HttpPost("admin/ofertas-curso/{ofertaId:guid}/turmas")]
    [EndpointName("CadastrarTurmaDeIngresso")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.OfertasCursoManter, ResourceTipo = ResourceTiposConfiguracao.OfertaCurso)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Cadastrar(
        Guid ofertaId, [FromBody] DadosDaTurmaDeIngresso dados, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dados);

        Result<Guid> resultado = await _commandBus
            .Send(new CadastrarTurmaDeIngressoCommand(ofertaId, dados), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess
            ? CreatedAtAction(nameof(ObterPorId), new { ofertaId, turmaId = resultado.Value }, resultado.Value)
            : resultado.ToActionResult(_mapper);
    }

    /// <summary>Substitui a turma inteira: quem altera reenvia os seis campos. Idempotency-Key obrigatório (ADR-0027).</summary>
    [HttpPut("admin/ofertas-curso/{ofertaId:guid}/turmas/{turmaId:guid}")]
    [EndpointName("AlterarTurmaDeIngresso")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.OfertasCursoManter, ResourceTipo = ResourceTiposConfiguracao.OfertaCurso)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Alterar(
        Guid ofertaId, Guid turmaId, [FromBody] DadosDaTurmaDeIngresso dados, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dados);

        Result resultado = await _commandBus
            .Send(new AlterarTurmaDeIngressoCommand(ofertaId, turmaId, dados), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }

    /// <summary>Exclui a turma (exclusão física): o número e o nome voltam a ficar livres.</summary>
    [HttpDelete("admin/ofertas-curso/{ofertaId:guid}/turmas/{turmaId:guid}")]
    [EndpointName("ExcluirTurmaDeIngresso")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.OfertasCursoManter, ResourceTipo = ResourceTiposConfiguracao.OfertaCurso)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Excluir(Guid ofertaId, Guid turmaId, CancellationToken cancellationToken)
    {
        Result resultado = await _commandBus
            .Send(new ExcluirTurmaDeIngressoCommand(ofertaId, turmaId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(_mapper);
    }
}
