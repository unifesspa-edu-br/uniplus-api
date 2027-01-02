namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Exige a permissão de publicar os documentos da fase para publicar o resultado de uma chamada, na unidade que conduz a fase na versão
/// publicada vigente (ADR-0159). O resultado da rota é o da versão que a chamada fixou. Roda como filtro de autorização, antes do
/// <i>model binding</i> e da resposta guardada pela <c>Idempotency-Key</c>: quem perdeu o acesso não recebe a resposta de um pedido
/// anterior.
/// </summary>
/// <remarks>O comando confere o acesso de novo depois de bloquear o processo.</remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigePublicarResultadoDaChamadaAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IServiceProvider servicos = context.HttpContext.RequestServices;
        await RespostaDoResultadoDaChamada.ResponderAsync(context, AcessoAPublicacaoDaChamada.DecidirAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(),
            servicos.GetRequiredService<ItemDaChamada>(),
            servicos.GetRequiredService<IUnidadeDaFaseNaVersaoVigente>(),
            RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado),
            RotaDoProcesso.Id(context, "chamadaId"),
            RotaDoProcesso.ItemPrevistoId(context),
            context.HttpContext.RequestAborted)).ConfigureAwait(false);
    }
}
