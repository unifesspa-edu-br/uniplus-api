namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// O que os filtros do resultado preliminar por chamada respondem: a recusa é o <c>404</c> do próprio resultado, igual ao da rota que
/// não o encontra, para não dizer se falta permissão ou se ele não existe.
/// </summary>
internal static class RespostaDoResultadoDaChamada
{
    public static async Task ResponderAsync(AuthorizationFilterContext context, Task<ResultadoDoAcesso> decisao, DomainError? recusa = null)
    {
        // A recusa encerra o pedido antes dos filtros de ação, onde o [ResponseCache] atuaria.
        context.HttpContext.Response.Headers.CacheControl = "no-store";

        IServiceProvider servicos = context.HttpContext.RequestServices;
        ResultadoDoAcesso resultado = await decisao.ConfigureAwait(false);

        context.Result = RespostaDoAcesso.Para(
            resultado,
            () => Result.Failure(recusa ?? ResultadoDaChamadaErrors.NaoEncontrado()).ToActionResult(servicos.GetRequiredService<IDomainErrorMapper>()),
            () => RotaDoProcesso.Impedido(servicos));
    }
}
