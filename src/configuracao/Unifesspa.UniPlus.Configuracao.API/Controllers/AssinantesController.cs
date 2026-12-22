namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.API.Authorization;
using Unifesspa.UniPlus.Configuracao.API.Contracts.Requests;
using Unifesspa.UniPlus.Configuracao.API.Http;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.Assinantes;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A gestão das pessoas que podem assinar documentos de uma unidade (ADR-0193). A permissão
/// <c>configuracao:assinantes:manter</c> é decidida na unidade da rota antes de qualquer leitura: sem ela, a resposta é a
/// de cadastro inexistente. As escritas sobre um cadastro existente exigem o <c>If-Match</c> com a versão lida.
/// </summary>
[ApiController]
[Authorize]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
public sealed class AssinantesController(ICommandBus commands, IQueryBus queries, IDomainErrorMapper mapper) : ControllerBase
{
    private const string Colecao = "unidades/{unidadeId:guid}/assinantes";
    private const string Item = Colecao + "/{id:guid}";
    private const string DescricaoDoSelo = "A versão do cadastro que a resposta descreve, para o If-Match da próxima escrita.";

    /// <summary>Lista as pessoas cadastradas na unidade, com o CPF mascarado e sem contatos; a leitura de cada pessoa fica registrada.</summary>
    [HttpGet(Colecao)]
    [EndpointName("ListarAssinantesDaUnidade")]
    [ExigePermissaoNaUnidade(
        PermissaoConfiguracao.AssinantesManter,
        ResourceTipo = ResourceTiposConfiguracao.CadastroDeAssinantes,
        RegistroDaPermitida = RegistroDaDecisaoPermitida.Acao)]
    [VendorMediaType(Resource = "assinante", Versions = [1])]
    [ProducesResponseType(typeof(IReadOnlyList<AssinanteDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar(Guid unidadeId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AssinanteDto>> resultado = await queries.Send(new ListarAssinantesDaUnidadeQuery(unidadeId), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>Mostra uma pessoa da unidade, com o CPF mascarado e sem contatos; o <c>ETag</c> é a versão do cadastro.</summary>
    [HttpGet(Item)]
    [EndpointName("ObterAssinanteDaUnidade")]
    [ExigePermissaoNaUnidade(
        PermissaoConfiguracao.AssinantesManter,
        ResourceTipo = ResourceTiposConfiguracao.CadastroDeAssinantes,
        RegistroDaPermitida = RegistroDaDecisaoPermitida.Acao)]
    [VendorMediaType(Resource = "assinante", Versions = [1])]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [ProducesResponseType(typeof(AssinanteDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obter(Guid unidadeId, Guid id, CancellationToken cancellationToken) =>
        ComSelo(await queries.Send(new ObterAssinanteQuery(unidadeId, id), cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// Entrega o e-mail e o telefone da pessoa. A leitura fica registrada por pessoa, e a resposta nunca é guardada em
    /// cache. O registro é do manejador da leitura: o filtro de acesso grava só a recusa.
    /// </summary>
    [HttpGet(Item + "/contatos")]
    [EndpointName("LerContatosDoAssinante")]
    [ExigePermissaoNaUnidade(
        PermissaoConfiguracao.AssinantesManter,
        ResourceTipo = ResourceTiposConfiguracao.ContatosDeAssinante,
        RegistroDaPermitida = RegistroDaDecisaoPermitida.Acao)]
    [VendorMediaType(Resource = "contatos-de-assinante", Versions = [1])]
    [EmiteHeader("Cache-Control", "Sempre no-store: o contato da pessoa não é guardado em cache.")]
    [ProducesResponseType(typeof(ContatosDoAssinanteDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> LerContatos(Guid unidadeId, Guid id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Result<ContatosDoAssinanteDto> resultado = await queries.Send(new LerContatosDoAssinanteQuery(unidadeId, id), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }

    /// <summary>Cadastra a pessoa na unidade: nasce ativa, com o aceite pendente, e o convite segue por e-mail.</summary>
    [HttpPost(Colecao)]
    [EndpointName("CadastrarAssinante")]
    [ExigePermissaoNaUnidade(PermissaoConfiguracao.AssinantesManter, ResourceTipo = ResourceTiposConfiguracao.CadastroDeAssinantes)]
    [RequiresIdempotencyKey]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [EmiteHeader("Location", "Endereço do cadastro criado.", Status = "201")]
    [ProducesResponseType(typeof(AssinanteDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Cadastrar(Guid unidadeId, [FromBody] CadastrarAssinanteRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Result<AssinanteDto> resultado = await commands.Send(
            new CadastrarAssinanteCommand(unidadeId, request.Nome, request.Cpf, request.Email, request.Telefone), cancellationToken).ConfigureAwait(false);
        if (resultado.Value is not { } assinante)
        {
            return resultado.ToActionResult(mapper);
        }

        Response.Headers.ETag = PrecondicaoDoCadastroDeAssinantes.Selo(assinante.VersaoDoCadastro);
        return CreatedAtAction(nameof(Obter), new { unidadeId, id = assinante.Id }, assinante);
    }

    /// <summary>Altera nome e contatos. Campo omitido conserva o valor; campo informado como nulo é recusado (422).</summary>
    [HttpPatch(Item)]
    [EndpointName("AlterarNomeEContatosDoAssinante")]
    [ExigePermissaoNaUnidade(PermissaoConfiguracao.AssinantesManter, ResourceTipo = ResourceTiposConfiguracao.CadastroDeAssinantes)]
    [PrecondicaoObrigatoria(StatusDaVersaoFraca = StatusCodes.Status400BadRequest)]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [ProducesResponseType(typeof(AssinanteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, Description = DescricoesDasRecusasDeAssinantes.CorpoOuVersaoRecusados)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, Description = DescricoesDasRecusasDeAssinantes.GravacaoSimultanea)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> Alterar(
        Guid unidadeId, Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, [FromBody] AlterarAssinanteRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        IfMatchDoCadastro precondicao = PrecondicaoDoCadastroDeAssinantes.Ler(Request.Headers.IfMatch);
        IReadOnlyList<FieldError> nulos = request.NulosInformados();
        return precondicao.Forma == FormaDoIfMatch.Informada && nulos.Count > 0
            ? Result<AssinanteDto>.ValidationFailure(nulos).ToActionResult(mapper)
            : ComSelo(await commands.Send(request.ParaComando(unidadeId, id, precondicao), cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Muda o cadastro para outra unidade ativa e abre um aceite novo. A permissão vale na unidade de origem, a da rota.</summary>
    [HttpPost(Item + "/transferencia")]
    [EndpointName("TransferirAssinante")]
    [ExigePermissaoNaUnidade(PermissaoConfiguracao.AssinantesManter, ResourceTipo = ResourceTiposConfiguracao.CadastroDeAssinantes)]
    [PrecondicaoObrigatoria(StatusDaVersaoFraca = StatusCodes.Status400BadRequest)]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [ProducesResponseType(typeof(AssinanteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, Description = DescricoesDasRecusasDeAssinantes.CorpoOuVersaoRecusados)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, Description = DescricoesDasRecusasDeAssinantes.GravacaoSimultanea)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> Transferir(
        Guid unidadeId, Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, [FromBody] TransferirAssinanteRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return EscreverAsync(versao => new TransferirAssinanteCommand(unidadeId, id, versao, request.UnidadeDeDestinoId ?? Guid.Empty), cancellationToken);
    }

    /// <summary>Desativa o cadastro, conservando o aceite já dado.</summary>
    [HttpPost(Item + "/desativacao")]
    [EndpointName("DesativarAssinante")]
    [ExigePermissaoNaUnidade(PermissaoConfiguracao.AssinantesManter, ResourceTipo = ResourceTiposConfiguracao.CadastroDeAssinantes)]
    [PrecondicaoObrigatoria(StatusDaVersaoFraca = StatusCodes.Status400BadRequest)]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [ProducesResponseType(typeof(AssinanteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, Description = DescricoesDasRecusasDeAssinantes.VersaoRecusada)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, Description = DescricoesDasRecusasDeAssinantes.PessoaJaInativa)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> Desativar(Guid unidadeId, Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        EscreverAsync(versao => new DesativarAssinanteCommand(unidadeId, id, versao), cancellationToken);

    /// <summary>Reativa o cadastro e abre um aceite novo.</summary>
    [HttpPost(Item + "/reativacao")]
    [EndpointName("ReativarAssinante")]
    [ExigePermissaoNaUnidade(PermissaoConfiguracao.AssinantesManter, ResourceTipo = ResourceTiposConfiguracao.CadastroDeAssinantes)]
    [PrecondicaoObrigatoria(StatusDaVersaoFraca = StatusCodes.Status400BadRequest)]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [ProducesResponseType(typeof(AssinanteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, Description = DescricoesDasRecusasDeAssinantes.VersaoRecusada)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, Description = DescricoesDasRecusasDeAssinantes.PessoaJaAtiva)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> Reativar(Guid unidadeId, Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        EscreverAsync(versao => new ReativarAssinanteCommand(unidadeId, id, versao), cancellationToken);

    /// <summary>Reenvia o convite de aceite, só a quem está ativo e com o aceite pendente.</summary>
    [HttpPost(Item + "/reenvio-do-convite")]
    [EndpointName("ReenviarConviteDoAssinante")]
    [ExigePermissaoNaUnidade(PermissaoConfiguracao.AssinantesManter, ResourceTipo = ResourceTiposConfiguracao.CadastroDeAssinantes)]
    [PrecondicaoObrigatoria(StatusDaVersaoFraca = StatusCodes.Status400BadRequest)]
    [EmiteETag(Descricao = DescricaoDoSelo)]
    [ProducesResponseType(typeof(AssinanteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, Description = DescricoesDasRecusasDeAssinantes.VersaoRecusada)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, Description = DescricoesDasRecusasDeAssinantes.ConviteSemPendencia)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> ReenviarConvite(Guid unidadeId, Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        EscreverAsync(versao => new ReenviarConviteDoAssinanteCommand(unidadeId, id, versao), cancellationToken);

    /// <summary>Remove o cadastro de quem nunca aceitou o papel; quem já aceitou apenas se desativa.</summary>
    [HttpDelete(Item)]
    [EndpointName("RemoverAssinante")]
    [ExigePermissaoNaUnidade(PermissaoConfiguracao.AssinantesManter, ResourceTipo = ResourceTiposConfiguracao.CadastroDeAssinantes)]
    [PrecondicaoObrigatoria(StatusDaVersaoFraca = StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, Description = DescricoesDasRecusasDeAssinantes.VersaoRecusada)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, Description = DescricoesDasRecusasDeAssinantes.RemocaoDeQuemJaAceitou)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> Remover(Guid unidadeId, Guid id, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        Result resultado = await commands.Send(
            new RemoverAssinanteCommand(unidadeId, id, PrecondicaoDoCadastroDeAssinantes.Ler(Request.Headers.IfMatch)), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? NoContent() : resultado.ToActionResult(mapper);
    }

    private async Task<IActionResult> EscreverAsync(
        Func<IfMatchDoCadastro, ICommand<Result<AssinanteDto>>> comando, CancellationToken cancellationToken) =>
        ComSelo(await commands.Send(comando(PrecondicaoDoCadastroDeAssinantes.Ler(Request.Headers.IfMatch)), cancellationToken).ConfigureAwait(false));

    private IActionResult ComSelo(Result<AssinanteDto> resultado)
    {
        if (resultado.Value is not { } assinante)
        {
            return resultado.ToActionResult(mapper);
        }

        Response.Headers.ETag = PrecondicaoDoCadastroDeAssinantes.Selo(assinante.VersaoDoCadastro);
        return Ok(assinante);
    }
}
