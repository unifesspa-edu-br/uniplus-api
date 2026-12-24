namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Exige uma permissão da Seleção na unidade que conduz a fase da rota (<c>{processoSeletivoId}</c> e <c>{faseId}</c>) na versão vigente,
/// nas rotas do resultado preliminar de uma chamada. A fase que não se resolve responde o mesmo <c>404</c> de quem não tem a permissão.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ExigePermissaoNaFaseAttribute(PermissaoSelecao permissao)
    : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <summary>A permissão que esta exigência confere.</summary>
    public PermissaoSelecao Permissao => permissao;

    /// <inheritdoc />
    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return RespostaDoResultadoDaChamada.ResponderAsync(context, DecidirAsync(context));
    }

    private Task<ResultadoDoAcesso> DecidirAsync(AuthorizationFilterContext context)
    {
        IServiceProvider servicos = context.HttpContext.RequestServices;

        return AcessoAoProcesso.ExigirNaFaseAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(), servicos.GetRequiredService<IUnidadeDaFaseNaVersaoVigente>(),
            RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado), RotaDoProcesso.FaseId(context), permissao.Requisito,
            context.HttpContext.RequestAborted);
    }
}
