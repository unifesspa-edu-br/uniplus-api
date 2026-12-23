namespace Unifesspa.UniPlus.Ingresso.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;

using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O que os filtros de acesso na fase têm em comum: ler a fase da rota e responder a decisão.</summary>
internal static class AcessoNaFaseDaRota
{
    /// <summary>Os identificadores do processo e da fase (<c>{processoSeletivoId}</c> e <c>{faseId}</c>).</summary>
    public static (Guid ProcessoSeletivoId, Guid FaseId) Ids(AuthorizationFilterContext context) =>
        (IdDaRota(context, "processoSeletivoId"), IdDaRota(context, "faseId"));

    public static async Task ResponderAsync(AuthorizationFilterContext context, Task<AcessoNaFase> decisao)
    {
        // A recusa encerra o pedido antes dos filtros de ação, onde o [ResponseCache] atuaria.
        context.HttpContext.Response.Headers.CacheControl = "no-store";

        IServiceProvider servicos = context.HttpContext.RequestServices;
        AcessoNaFase acesso = await decisao.ConfigureAwait(false);

        context.Result = RespostaDoAcesso.Para(
            acesso.Resultado,
            () => Result.Failure(acesso.Recusa!).ToActionResult(servicos.GetRequiredService<IDomainErrorMapper>()));
    }

    // A rota exige o guid; o que faltar vira o identificador vazio, que não existe e cai na recusa.
    private static Guid IdDaRota(AuthorizationFilterContext context, string parametro) =>
        context.RouteData.Values.TryGetValue(parametro, out object? valor) && Guid.TryParse(valor?.ToString(), out Guid id)
            ? id
            : Guid.Empty;
}
