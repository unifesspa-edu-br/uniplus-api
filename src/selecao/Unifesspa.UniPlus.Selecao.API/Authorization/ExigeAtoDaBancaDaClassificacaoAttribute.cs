namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>Exige, antes da leitura do corpo, acesso ao ato da banca que avalia a classificação.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeAtoDaBancaDaClassificacaoAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <summary>Confere o acesso ao ato da banca que avalia a classificação.</summary>
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Guid processoId = RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado);
        AtoAutorizadoDaBanca? ato = await context.HttpContext.RequestServices.GetRequiredService<ResolvedorDoAtoDaBancaDaClassificacao>()
            .ResolverAsync(processoId, RotaDoProcesso.FaseId(context), RotaDoProcesso.BancaId(context), context.HttpContext.RequestAborted)
            .ConfigureAwait(false);
        await DecisaoDoAcessoAoAtoDaBanca.DecidirAsync(context, ato, processoId, PermissaoSelecao.InscricoesEmitirParecerDeClassificacao,
            () => context.HttpContext.RequestServices.GetRequiredService<IVerificadorDeAcesso>()).ConfigureAwait(false);
    }
}
