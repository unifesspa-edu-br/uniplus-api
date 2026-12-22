namespace Unifesspa.UniPlus.Ingresso.API.Authorization;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Results;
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

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        // A recusa encerra o pedido antes dos filtros de ação, onde o [ResponseCache] atuaria.
        context.HttpContext.Response.Headers.CacheControl = "no-store";

        IServiceProvider servicos = context.HttpContext.RequestServices;
        AcessoNaFase acesso = await DecidirAsync(context).ConfigureAwait(false);

        context.Result = RespostaDoAcesso.Para(
            acesso.Resultado,
            () => Result.Failure(acesso.Recusa!).ToActionResult(servicos.GetRequiredService<IDomainErrorMapper>()));
    }

    private Task<AcessoNaFase> DecidirAsync(AuthorizationFilterContext context) =>
        context.HttpContext.RequestServices.GetRequiredService<IAcessoNaFaseDoProcesso>()
            .ExigirAsync(
                permissao.Requisito,
                IdDaRota(context, "processoSeletivoId"),
                IdDaRota(context, "faseId"),
                context.HttpContext.RequestAborted);

    // A rota exige o guid; o que faltar vira o identificador vazio, que não existe e cai na recusa.
    private static Guid IdDaRota(AuthorizationFilterContext context, string parametro) =>
        context.RouteData.Values.TryGetValue(parametro, out object? valor) && Guid.TryParse(valor?.ToString(), out Guid id)
            ? id
            : Guid.Empty;
}
