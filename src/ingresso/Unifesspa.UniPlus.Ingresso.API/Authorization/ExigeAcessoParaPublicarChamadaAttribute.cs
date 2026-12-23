namespace Unifesspa.UniPlus.Ingresso.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;

using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Exige, na unidade que conduz a fase da rota, tudo o que <see cref="AcessoParaPublicarChamada"/> lista, antes da
/// leitura do corpo e antes da resposta guardada da mesma chave de idempotência.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ExigeAcessoParaPublicarChamadaAttribute
    : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return AcessoNaFaseDaRota.ResponderAsync(context, DecidirAsync(context));
    }

    private static Task<AcessoNaFase> DecidirAsync(AuthorizationFilterContext context)
    {
        (Guid processoSeletivoId, Guid faseId) = AcessoNaFaseDaRota.Ids(context);

        return AcessoParaPublicarChamada.ExigirAsync(
            context.HttpContext.RequestServices.GetRequiredService<IAcessoNaFaseDoProcesso>(),
            processoSeletivoId,
            faseId,
            context.HttpContext.RequestAborted);
    }
}
