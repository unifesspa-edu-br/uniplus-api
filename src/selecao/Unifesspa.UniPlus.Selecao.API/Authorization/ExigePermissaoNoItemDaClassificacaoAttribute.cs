namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>
/// Exige a permissão na unidade responsável pela fase do item do edital da rota (<c>{processoSeletivoId}</c> e
/// <c>{produtoId}</c>), lida na versão publicada vigente, e não na unidade dona do processo (ADR-0159).
/// </summary>
/// <remarks>
/// Negado, processo inexistente e item inexistente respondem o mesmo <c>404</c>; quem está inscrito no processo recebe <c>403</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigePermissaoNoItemDaClassificacaoAttribute(PermissaoSelecao permissao) : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    private const string Chave = "Unifesspa.UniPlus.Selecao.ItemDaClassificacao";

    /// <summary>A permissão que esta exigência confere.</summary>
    public PermissaoSelecao Permissao => permissao;

    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IServiceProvider servicos = context.HttpContext.RequestServices;
        CancellationToken cancelamento = context.HttpContext.RequestAborted;
        Guid processoId = RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado);
        ItemDaClassificacao? item = await servicos.GetRequiredService<ResolvedorDoItemDaClassificacao>()
            .ResolverAsync(processoId, RotaDoProcesso.ItemPrevistoId(context), cancelamento).ConfigureAwait(false);
        ResultadoDoAcesso resultado = await AcessoAoProcesso.ExigirNaUnidadeAsync(servicos.GetRequiredService<IVerificadorDeAcesso>(),
            item?.Fase.UnidadeId, permissao, _ => AcessoAoProcesso.ResourceDaClassificacao(item!.Fase, processoId), cancelamento).ConfigureAwait(false);
        context.HttpContext.Items[Chave] = item;
        context.Result = RespostaDoAcesso.Para(resultado, () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
    }

    /// <summary>O item em que o acesso foi decidido; só existe depois de o filtro permitir a requisição.</summary>
    internal static ItemDaClassificacao ItemAutorizado(HttpContext contexto) =>
        contexto.Items.TryGetValue(Chave, out object? guardado) && guardado is ItemDaClassificacao item
            ? item
            : throw new InvalidOperationException("A ação exige o filtro que autoriza o item da classificação, e ele não deixou o item na requisição.");
}
