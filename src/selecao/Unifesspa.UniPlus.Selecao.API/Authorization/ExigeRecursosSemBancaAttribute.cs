namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>Exige acesso aos recursos da fase que aguardam banca.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeRecursosSemBancaAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    private const string ChaveDaFase = "uniplus.selecao.fase-com-recursos-sem-banca";

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        IServiceProvider servicos = context.HttpContext.RequestServices;
        AcessoAosRecursosDaFase acesso = await servicos.GetRequiredService<AcessoAosRecursosSemBanca>().DecidirAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(),
            (RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado), RotaDoProcesso.FaseId(context)),
            context.HttpContext.RequestAborted).ConfigureAwait(false);
        context.HttpContext.Items[ChaveDaFase] = acesso.Fase;
        context.Result = RespostaDoAcesso.Para(acesso.Resultado,
            () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
    }

    internal static FaseComRecursosSemBanca FaseAutorizada(HttpContext contexto) =>
        contexto.Items[ChaveDaFase] as FaseComRecursosSemBanca
            ?? throw new InvalidOperationException("A ação não passou pela autorização dos recursos sem banca.");
}
