namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>
/// Exige uma permissão da Seleção sobre a banca de etapa da rota que analisa cadastros, na versão vigente da configuração, para os atos
/// que valem na banca que decide por votação. Como o cadastro se decide, quem diz é o ato, pela versão que a chamada segue. Roda
/// como filtro de autorização, antes do <i>model binding</i>.
/// </summary>
/// <remarks>
/// O processo ou a banca que não existe, a banca que não analisa cadastros e o acesso negado respondem o mesmo <c>404</c> do
/// processo inexistente. O impedimento por inscrição no processo responde <c>403</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeAtoDaBancaQueAnalisaCadastrosAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <summary>Cria a exigência.</summary>
    /// <param name="permissao">Permissão exigida no ato da banca, na unidade responsável pela fase.</param>
    public ExigeAtoDaBancaQueAnalisaCadastrosAttribute(PermissaoSelecao permissao) => Permissao = permissao;

    /// <summary>A permissão que esta exigência confere.</summary>
    public PermissaoSelecao Permissao { get; }

    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Guid processoId = RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado);
        AtoAutorizadoDaBanca? ato = await context.HttpContext.RequestServices.GetRequiredService<ResolvedorDoAtoDaBancaDaEtapa>()
            .ResolverParaAAnaliseAsync(processoId, RotaDoProcesso.FaseId(context), RotaDoProcesso.EtapaId(context), RotaDoProcesso.BancaId(context),
                context.HttpContext.RequestAborted)
            .ConfigureAwait(false);
        await DecisaoDoAcessoAoAtoDaBanca.DecidirAsync(context, ato, processoId, Permissao,
            () => context.HttpContext.RequestServices.GetRequiredService<IVerificadorDeAcesso>()).ConfigureAwait(false);
    }
}
