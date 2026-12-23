namespace Unifesspa.UniPlus.Ingresso.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;

using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Exige uma permissão do Ingresso na unidade que conduz a fase da rota (<c>{processoSeletivoId}</c> e <c>{faseId}</c>),
/// antes da leitura do corpo: a recusa de acesso não depende de o pedido ser válido (ADR-0159).
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ExigePermissaoNaFaseAttribute(PermissaoIngresso permissao)
    : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <summary>A permissão que esta exigência confere.</summary>
    public PermissaoIngresso Permissao => permissao;

    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return AcessoNaFaseDaRota.ResponderAsync(context, DecidirAsync(context));
    }

    private Task<AcessoNaFase> DecidirAsync(AuthorizationFilterContext context)
    {
        (Guid processoSeletivoId, Guid faseId) = AcessoNaFaseDaRota.Ids(context);

        return context.HttpContext.RequestServices.GetRequiredService<IAcessoNaFaseDoProcesso>()
            .ExigirAsync(permissao.Requisito, processoSeletivoId, faseId, context.HttpContext.RequestAborted);
    }
}
