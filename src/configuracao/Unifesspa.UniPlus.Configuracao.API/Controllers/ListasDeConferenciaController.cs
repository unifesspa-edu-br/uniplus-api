namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.API.Authorization;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ListasDeConferencia;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

[ApiController]
[Authorize]
public sealed class ListasDeConferenciaController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    private const string ResourceTag = "admin-listas-de-conferencia";
    private const string ResourceTagParaBanca = "listas-de-conferencia-para-banca";

    [HttpGet("admin/listas-de-conferencia")]
    [EndpointName("ListarListasDeConferencia")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ListasDeConferenciaConsultar, OuEmAlgumaUnidade = PermissaoConfiguracao.ListasDeConferenciaConsultarNaUnidade, ResourceTipo = ResourceTiposConfiguracao.ListaDeConferencia)]
    [VendorMediaType(Resource = "lista-de-conferencia", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<ListaDeConferenciaDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar([FromCursor(ResourceTag)] PageRequest page, [FromQuery] bool? ativo = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ListarListasDeConferenciaResult resultado = await queryBus.Send(new ListarListasDeConferenciaQuery(page.AfterSortKey, page.AfterId, page.Limit, page.Direction, ativo), cancellationToken).ConfigureAwait(false);
        return await this.OkPaginatedAsync(resultado.Items, resultado.Anterior, resultado.Proximo, page, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    [HttpGet("admin/listas-de-conferencia/{id:guid}")]
    [EndpointName("ObterListaDeConferencia")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ListasDeConferenciaConsultar, OuEmAlgumaUnidade = PermissaoConfiguracao.ListasDeConferenciaConsultarNaUnidade, ResourceTipo = ResourceTiposConfiguracao.ListaDeConferencia)]
    [VendorMediaType(Resource = "lista-de-conferencia", Versions = [1])]
    [ProducesResponseType(typeof(ListaDeConferenciaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken)
    {
        Result<ListaDeConferenciaDto> resultado = await queryBus.Send(new ObterListaDeConferenciaQuery(id), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    [HttpGet("admin/processos-seletivos/{processoSeletivoId:guid}/listas-de-conferencia-para-banca")]
    [EndpointName("ListarListasDeConferenciaParaBanca")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ListasDeConferenciaConsultar, OuEmAlgumaUnidade = PermissaoConfiguracao.ListasDeConferenciaConsultarNaUnidade, ResourceTipo = ResourceTiposConfiguracao.ListaDeConferencia)]
    [ExigeConfigurarOProcessoDaRota]
    [VendorMediaType(Resource = "lista-de-conferencia", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<ListaDeConferenciaDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListarParaBanca([FromCursor(ResourceTagParaBanca)] PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ListarListasDeConferenciaResult resultado = await queryBus.Send(new ListarListasDeConferenciaAtivasQuery(page.AfterSortKey, page.AfterId, page.Limit, page.Direction), cancellationToken).ConfigureAwait(false);
        return await this.OkPaginatedAsync(resultado.Items, resultado.Anterior, resultado.Proximo, page, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    [HttpGet("admin/processos-seletivos/{processoSeletivoId:guid}/listas-de-conferencia-para-banca/{id:guid}")]
    [EndpointName("ObterListaDeConferenciaParaBanca")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ListasDeConferenciaConsultar, OuEmAlgumaUnidade = PermissaoConfiguracao.ListasDeConferenciaConsultarNaUnidade, ResourceTipo = ResourceTiposConfiguracao.ListaDeConferencia)]
    [ExigeConfigurarOProcessoDaRota]
    [VendorMediaType(Resource = "lista-de-conferencia", Versions = [1])]
    [ProducesResponseType(typeof(ListaDeConferenciaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ObterParaBanca(Guid id, CancellationToken cancellationToken)
    {
        Result<ListaDeConferenciaDto> resultado = await queryBus.Send(new ObterListaDeConferenciaAtivaQuery(id), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    [HttpPost("admin/listas-de-conferencia")]
    [EndpointName("CadastrarListaDeConferencia")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ListasDeConferenciaManter, ResourceTipo = ResourceTiposConfiguracao.ListaDeConferencia)]
    [RequiresIdempotencyKey]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    public async Task<IActionResult> Criar([FromBody] CriarListaDeConferenciaCommand command, CancellationToken cancellationToken)
    {
        Result<Guid> resultado = await commandBus.Send(command, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? CreatedAtAction(nameof(Obter), new { id = resultado.Value }, resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>
    /// Atualiza a lista. Em cada item, <c>condicoes</c> ausente apaga a condição e o item vale para todos;
    /// <c>[]</c> significa que não vale para ninguém. Cada condição usa <c>dado</c>, <c>operador</c> e
    /// <c>valor</c>, no mesmo formato das condições da banca na Seleção.
    /// </summary>
    [HttpPut("admin/listas-de-conferencia/{id:guid}")]
    [EndpointName("AlterarListaDeConferencia")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ListasDeConferenciaManter, ResourceTipo = ResourceTiposConfiguracao.ListaDeConferencia)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Atualizar(Guid id, [FromBody] EdicaoDaListaDeConferenciaInput request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Enviar(new AtualizarListaDeConferenciaCommand(id, request.Nome, request.Descricao, request.Itens), cancellationToken);
    }

    [HttpPost("admin/listas-de-conferencia/{id:guid}/ativacao")]
    [EndpointName("ReativarListaDeConferencia")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ListasDeConferenciaManter, ResourceTipo = ResourceTiposConfiguracao.ListaDeConferencia)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Reativar(Guid id, CancellationToken cancellationToken) => Enviar(new AtivarListaDeConferenciaCommand(id), cancellationToken);

    [HttpDelete("admin/listas-de-conferencia/{id:guid}")]
    [EndpointName("DesativarListaDeConferencia")]
    [ExigePermissao<PermissaoConfiguracao>(PermissaoConfiguracao.ListasDeConferenciaManter, ResourceTipo = ResourceTiposConfiguracao.ListaDeConferencia)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Desativar(Guid id, CancellationToken cancellationToken) => Enviar(new DesativarListaDeConferenciaCommand(id), cancellationToken);

    private async Task<IActionResult> Enviar(ICommand<Result> command, CancellationToken cancellationToken)
    {
        Result resultado = await commandBus.Send(command, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }
}
