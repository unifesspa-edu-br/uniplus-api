namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>
/// Exige uma permissão da Seleção sobre a banca de etapa da rota, que pode ser a que avalia o mérito ou a que confere e pede reenvio, na
/// versão vigente da configuração. Roda como filtro de autorização, antes do <i>model binding</i>.
/// </summary>
/// <remarks>
/// O processo ou a banca que não existe, a banca em que ninguém assume cadastros e o acesso negado respondem o mesmo <c>404</c> do processo
/// inexistente. O impedimento por inscrição no processo responde <c>403</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeAtoDaBancaEmQueSeAssumeCadastroAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <summary>Cria a exigência.</summary>
    /// <param name="permissao">Permissão exigida no ato da banca, na unidade responsável pela fase.</param>
    public ExigeAtoDaBancaEmQueSeAssumeCadastroAttribute(PermissaoSelecao permissao) => Permissao = permissao;

    /// <summary>A permissão que esta exigência confere.</summary>
    public PermissaoSelecao Permissao { get; }

    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Guid processoId = RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado);
        AtoAutorizadoDaBanca? ato = await context.HttpContext.RequestServices.GetRequiredService<ResolvedorDoAtoDaBancaDaEtapa>()
            .ResolverParaAssumirAsync(processoId, RotaDoProcesso.FaseId(context), RotaDoProcesso.EtapaId(context), RotaDoProcesso.BancaId(context),
                context.HttpContext.RequestAborted)
            .ConfigureAwait(false);
        await DecisaoDoAcessoAoAtoDaBanca.DecidirAsync(context, ato, processoId, Permissao,
            () => context.HttpContext.RequestServices.GetRequiredService<IVerificadorDeAcesso>()).ConfigureAwait(false);
    }
}
