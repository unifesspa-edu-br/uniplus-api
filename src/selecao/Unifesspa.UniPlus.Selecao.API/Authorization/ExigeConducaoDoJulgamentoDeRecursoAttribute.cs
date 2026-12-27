namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>
/// Exige, antes de qualquer leitura da ação, a permissão de propor, devolver e decidir o recurso, que depende de como a banca
/// decide na versão vigente: onde uma só pessoa decide, a de julgar; onde a banca vota, a de presidir o julgamento.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeConducaoDoJulgamentoDeRecursoAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <summary>Confere o acesso ao ato da banca de recurso.</summary>
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Guid processoId = RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado);
        AtoAutorizadoDaBanca? ato = await context.HttpContext.RequestServices.GetRequiredService<ResolvedorDoAtoDaBancaDeRecurso>()
            .ResolverAsync(processoId, RotaDoProcesso.FaseId(context), RotaDoProcesso.BancaId(context), context.HttpContext.RequestAborted)
            .ConfigureAwait(false);
        await DecisaoDoAcessoAoAtoDaBanca.DecidirAsync(context, ato, processoId, PermissaoDeConduzirOJulgamento.DoAto(ato),
            () => context.HttpContext.RequestServices.GetRequiredService<IVerificadorDeAcesso>()).ConfigureAwait(false);
    }
}
