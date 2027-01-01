namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>
/// Exige uma permissão da Seleção em ao menos uma fase do processo da rota (<c>{processoSeletivoId}</c>), na unidade que conduz a fase na
/// versão vigente, para a rota do resultado preliminar que não aponta uma fase. Quem a tem em alguma fase passa, e a consulta só entrega o
/// que é das fases em que a permissão vale.
/// </summary>
/// <remarks>
/// O pedido entra no registro de acesso com a fase que permitiu ou, sem nenhuma que permita, com a recusa de cada fase avaliada. O processo
/// inexistente, sem versão vigente ou sem fase com unidade responde o mesmo <c>404</c> de quem não tem a permissão, sem registro.
/// </remarks>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ExigePermissaoEmAlgumaFaseAttribute(PermissaoSelecao permissao)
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

        return servicos.GetRequiredService<AcessoEmAlgumaFase>().ExigirAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(), RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado), permissao,
            context.HttpContext.RequestAborted);
    }
}
