namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.TurmasDeIngresso;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Kernel.Results;

[ApiController]
[Authorize]
public sealed class TurmasDeIngressoController(ICommandBus comandos, IQueryBus consultas, IDomainErrorMapper mapper) : ControllerBase
{
    [HttpGet("ofertas-curso/{ofertaId:guid}/turmas")]
    [EndpointName("ListarTurmasDeIngresso")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "turma-de-ingresso", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<TurmaDeIngressoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar(Guid ofertaId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<TurmaDeIngressoDto>> resultado = await consultas.Send(new ListarTurmasDeIngressoQuery(ofertaId), cancellationToken).ConfigureAwait(false);
        return resultado.IsFailure ? resultado.ToActionResult(mapper) : Ok(resultado.Value!.Select(ComLink));
    }

    [HttpGet("ofertas-curso/{ofertaId:guid}/turmas/{turmaId:guid}")]
    [EndpointName("ObterTurmaDeIngresso")]
    [AllowAnonymous]
    [VendorMediaType(Resource = "turma-de-ingresso", Versions = [1])]
    [ProducesResponseType(typeof(TurmaDeIngressoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Obter(Guid ofertaId, Guid turmaId, CancellationToken cancellationToken)
    {
        Result<TurmaDeIngressoDto> resultado = await consultas.Send(new ObterTurmaDeIngressoQuery(ofertaId, turmaId), cancellationToken).ConfigureAwait(false);
        return resultado.IsFailure ? resultado.ToActionResult(mapper) : Ok(ComLink(resultado.Value!));
    }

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
    public async Task<IActionResult> Criar(Guid ofertaId, [FromBody] DeclaracaoDaTurmaDeIngresso declaracao, CancellationToken cancellationToken)
    {
        Result<Guid> resultado = await comandos.Send(new CriarTurmaDeIngressoCommand(ofertaId, declaracao), cancellationToken).ConfigureAwait(false);
        return resultado.IsFailure ? resultado.ToActionResult(mapper) : CreatedAtAction(nameof(Obter), new { ofertaId, turmaId = resultado.Value }, resultado.Value);
    }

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
    public async Task<IActionResult> Alterar(Guid ofertaId, Guid turmaId, [FromBody] DeclaracaoDaTurmaDeIngresso declaracao, CancellationToken cancellationToken)
    {
        Result resultado = await comandos.Send(new AlterarTurmaDeIngressoCommand(ofertaId, turmaId, declaracao), cancellationToken).ConfigureAwait(false);
        return resultado.IsFailure ? resultado.ToActionResult(mapper) : NoContent();
    }

    [HttpDelete("admin/ofertas-curso/{ofertaId:guid}/turmas/{turmaId:guid}")]
    [EndpointName("ExcluirTurmaDeIngresso")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.OfertasCursoManter, ResourceTipo = ResourceTiposConfiguracao.OfertaCurso)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Excluir(Guid ofertaId, Guid turmaId, CancellationToken cancellationToken)
    {
        Result resultado = await comandos.Send(new ExcluirTurmaDeIngressoCommand(ofertaId, turmaId), cancellationToken).ConfigureAwait(false);
        return resultado.IsFailure ? resultado.ToActionResult(mapper) : NoContent();
    }

    private TurmaDeIngressoDto ComLink(TurmaDeIngressoDto turma) => turma with
    {
        Links = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["self"] = Url.Action(nameof(Obter), new { ofertaId = turma.OfertaCursoId, turmaId = turma.Id })!,
        },
    };
}
