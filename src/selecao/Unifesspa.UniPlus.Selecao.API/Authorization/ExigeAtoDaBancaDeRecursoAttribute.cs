namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>Exige uma permissão da Seleção sobre o ato da banca de recurso, antes de qualquer leitura da ação.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeAtoDaBancaDeRecursoAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    private readonly PermissaoSelecao _permissao;

    /// <summary>Cria a exigência.</summary>
    /// <param name="permissao">Permissão exigida no ato da banca de recurso, na unidade da fase.</param>
    public ExigeAtoDaBancaDeRecursoAttribute(PermissaoSelecao permissao) => _permissao = permissao;

    /// <summary>A permissão que esta exigência confere.</summary>
    public PermissaoSelecao Permissao => _permissao;

    /// <summary>Confere o acesso ao ato da banca de recurso.</summary>
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Guid processoId = RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado);
        AtoAutorizadoDaBanca? ato = await context.HttpContext.RequestServices.GetRequiredService<ResolvedorDoAtoDaBancaDeRecurso>()
            .ResolverAsync(processoId, RotaDoProcesso.FaseId(context), RotaDoProcesso.BancaId(context), context.HttpContext.RequestAborted)
            .ConfigureAwait(false);
        await DecisaoDoAcessoAoAtoDaBanca.DecidirAsync(context, ato, processoId, _permissao,
            () => context.HttpContext.RequestServices.GetRequiredService<IVerificadorDeAcesso>()).ConfigureAwait(false);
    }
}
