namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

/// <summary>
/// Exige a permissão de indicar a banca na unidade que cuida das bancas de alguma análise da fase da rota e, quando a rota traz a
/// chamada, que ela seja dessa fase. Roda como filtro de autorização, antes do <i>model binding</i> e da resposta guardada pela
/// <c>Idempotency-Key</c>: quem perdeu o acesso não recebe a resposta de um pedido anterior. Falta de permissão e chamada que não é da
/// fase respondem o mesmo <c>404</c> do processo inexistente.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeIndicacaoDeBancaAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    private const string ParametroDaChamada = "chamadaId";
    private const string ChaveDaFase = "uniplus.selecao.fase-na-indicacao";
    private const string ChaveDaChamada = "uniplus.selecao.chamada-na-indicacao";

    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Aqui, e não na ação: vale também para a recusa e para a resposta repetida pela Idempotency-Key.
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        IServiceProvider servicos = context.HttpContext.RequestServices;
        ResultadoDoAcesso resultado = context.RouteData.Values.ContainsKey(ParametroDaChamada)
            ? await DecidirNaChamadaAsync(context, servicos).ConfigureAwait(false)
            : await DecidirNaFaseAsync(context, servicos).ConfigureAwait(false);

        context.Result = RespostaDoAcesso.Para(
            resultado, () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
    }

    private static async Task<ResultadoDoAcesso> DecidirNaFaseAsync(AuthorizationFilterContext context, IServiceProvider servicos)
    {
        AcessoAFaseNaIndicacao acesso = await AcessoAIndicacaoDeBanca.DecidirNaFaseAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(),
            servicos.GetRequiredService<AcessoAsAnalisesDaFase>(),
            (RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado), RotaDoProcesso.FaseId(context)),
            context.HttpContext.RequestAborted).ConfigureAwait(false);
        context.HttpContext.Items[ChaveDaFase] = acesso.Fase;
        return acesso.Resultado;
    }

    private static async Task<ResultadoDoAcesso> DecidirNaChamadaAsync(AuthorizationFilterContext context, IServiceProvider servicos)
    {
        AcessoAChamadaNaIndicacao acesso = await AcessoAIndicacaoDeBanca.DecidirNaChamadaAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(),
            servicos.GetRequiredService<AcessoAsAnalisesDaFase>(),
            servicos.GetRequiredService<IChamadasPublicadasReader>(),
            (RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado), RotaDoProcesso.FaseId(context),
                RotaDoProcesso.Id(context, ParametroDaChamada)),
            context.HttpContext.RequestAborted).ConfigureAwait(false);
        context.HttpContext.Items[ChaveDaChamada] = acesso.Chamada;
        return acesso.Resultado;
    }

    internal static FaseNaIndicacao FaseAutorizada(HttpContext contexto) =>
        contexto.Items[ChaveDaFase] as FaseNaIndicacao
            ?? throw new InvalidOperationException("A ação não passou pela autorização da indicação da banca.");

    internal static ChamadaNaIndicacao ChamadaAutorizada(HttpContext contexto) =>
        contexto.Items[ChaveDaChamada] as ChamadaNaIndicacao
            ?? throw new InvalidOperationException("A ação não passou pela autorização da indicação da banca.");
}
