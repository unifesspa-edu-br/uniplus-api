namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>Exige acesso ao encaminhamento do julgamento da rota.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeEncaminhamentoDoRecursoAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    private const string ChaveDoJulgamento = "uniplus.selecao.julgamento-no-encaminhamento";

    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        IServiceProvider servicos = context.HttpContext.RequestServices;
        AcessoAoJulgamentoSemBanca acesso = await servicos.GetRequiredService<AcessoAoEncaminhamentoDoRecurso>().DecidirAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(),
            (RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado), RotaDoProcesso.Id(context, "julgamentoId")),
            context.HttpContext.RequestAborted).ConfigureAwait(false);
        context.HttpContext.Items[ChaveDoJulgamento] = acesso.Julgamento;
        context.Result = RespostaDoAcesso.Para(acesso.Resultado,
            () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
    }

    internal static JulgamentoSobAcesso JulgamentoAutorizado(HttpContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        return contexto.Items[ChaveDoJulgamento] as JulgamentoSobAcesso
            ?? throw new InvalidOperationException("A ação não passou pela autorização do encaminhamento do recurso.");
    }
}
