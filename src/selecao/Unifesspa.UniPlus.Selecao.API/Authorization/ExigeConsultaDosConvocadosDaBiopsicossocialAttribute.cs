namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

/// <summary>
/// Exige a permissão de consultar os convocados para a avaliação biopsicossocial, com designação vigente numa banca de etapa que a faz,
/// e, quando a rota traz a chamada, que ela seja do processo e tenha convocados para a avaliação. Roda como filtro de autorização, antes
/// de ler o corpo. Falta de permissão ou de designação e chamada que não vale respondem o mesmo <c>404</c> do processo inexistente.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeConsultaDosConvocadosDaBiopsicossocialAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    private const string ParametroDaChamada = "chamadaId";
    private const string ChaveDaChamada = "uniplus.selecao.chamada-da-biopsicossocial";

    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Aqui, e não na ação: vale também para a recusa.
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        IServiceProvider servicos = context.HttpContext.RequestServices;
        ResultadoDoAcesso resultado = await DecidirAsync(
            context, servicos.GetRequiredService<AcessoAosConvocadosDaBiopsicossocial>()).ConfigureAwait(false);
        context.Result = RespostaDoAcesso.Para(
            resultado, () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
    }

    private static async Task<ResultadoDoAcesso> DecidirAsync(
        AuthorizationFilterContext context, AcessoAosConvocadosDaBiopsicossocial acesso)
    {
        Guid processoId = RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado);
        CancellationToken cancelamento = context.HttpContext.RequestAborted;
        IVerificadorDeAcesso verificador = context.HttpContext.RequestServices.GetRequiredService<IVerificadorDeAcesso>();
        if (!context.RouteData.Values.ContainsKey(ParametroDaChamada))
            return await acesso.ExigirAsync(verificador, processoId, cancelamento).ConfigureAwait(false);
        AcessoAChamadaDaBiopsicossocial naChamada = await acesso.ExigirNaChamadaAsync(
            verificador, processoId, RotaDoProcesso.Id(context, ParametroDaChamada), cancelamento).ConfigureAwait(false);
        context.HttpContext.Items[ChaveDaChamada] = naChamada.Chamada;
        return naChamada.Resultado;
    }

    internal static ChamadaDaBiopsicossocial ChamadaAutorizada(HttpContext contexto) =>
        contexto.Items[ChaveDaChamada] as ChamadaDaBiopsicossocial
            ?? throw new InvalidOperationException("A ação não passou pela autorização da consulta dos convocados.");
}
