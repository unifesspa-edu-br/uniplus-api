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
/// Exige uma permissão da Seleção na unidade que conduz a fase da rota (<c>{processoSeletivoId}</c> e <c>{faseId}</c>) na versão vigente.
/// A fase que não se resolve responde o mesmo <c>404</c> de quem não tem a permissão.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ExigePermissaoNaFaseAttribute(PermissaoSelecao permissao)
    : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <summary>Cria a exigência de uma entre duas permissões.</summary>
    /// <param name="permissao">Permissão principal, exigida na unidade responsável pela fase.</param>
    /// <param name="ouPermissao">Permissão que também admite a rota, avaliada na mesma unidade quando a principal nega.</param>
    public ExigePermissaoNaFaseAttribute(PermissaoSelecao permissao, PermissaoSelecao ouPermissao)
        : this(permissao) => OuPermissao = ouPermissao;

    /// <summary>A permissão que esta exigência confere.</summary>
    public PermissaoSelecao Permissao => permissao;

    /// <summary>A outra permissão que também admite a rota; nula quando só a principal admite.</summary>
    public PermissaoSelecao? OuPermissao { get; }

    private IReadOnlyList<PermissaoSelecao> Admitidas => OuPermissao is { } alternativa ? [Permissao, alternativa] : [Permissao];

    /// <summary>Se a recusa responde como processo não encontrado; sem isso, como resultado da chamada não encontrado.</summary>
    public bool RecusaComoProcesso { get; init; }

    /// <inheritdoc />
    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        Task<ResultadoDoAcesso> decisao = DecidirAsync(context);
        return RecusaComoProcesso ? ResponderComoProcessoAsync(context, decisao) : RespostaDoResultadoDaChamada.ResponderAsync(context, decisao);
    }

    private static async Task ResponderComoProcessoAsync(AuthorizationFilterContext context, Task<ResultadoDoAcesso> decisao)
    {
        IServiceProvider servicos = context.HttpContext.RequestServices;
        ResultadoDoAcesso resultado = await decisao.ConfigureAwait(false);
        context.Result = RespostaDoAcesso.Para(
            resultado, () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
    }

    private Task<ResultadoDoAcesso> DecidirAsync(AuthorizationFilterContext context)
    {
        IServiceProvider servicos = context.HttpContext.RequestServices;

        return OuPermissao is null ? AcessoAoProcesso.ExigirNaFaseAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(), servicos.GetRequiredService<IUnidadeDaFaseNaVersaoVigente>(),
            RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado), RotaDoProcesso.FaseId(context), permissao.Requisito,
            context.HttpContext.RequestAborted) : AcessoAoProcesso.ExigirAlgumaNaFaseAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(), servicos.GetRequiredService<IUnidadeDaFaseNaVersaoVigente>(),
            RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado), RotaDoProcesso.FaseId(context), Admitidas,
            context.HttpContext.RequestAborted);
    }
}
