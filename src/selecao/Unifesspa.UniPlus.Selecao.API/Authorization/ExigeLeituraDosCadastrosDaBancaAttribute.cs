namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>
/// Exige acesso à leitura dos cadastros que a banca de etapa da rota recebeu, na versão vigente da configuração: a banca de ato individual e a
/// de pré-análise, com a permissão de avaliar, e a que decide por votação, com a de avaliar ou a de conduzir. Roda como filtro de autorização, antes do <i>model binding</i>.
/// </summary>
/// <remarks>
/// O processo ou a banca que não existe, a banca que não lê cadastros e o acesso negado respondem o mesmo <c>404</c> do processo
/// inexistente. O impedimento por inscrição no processo responde <c>403</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeLeituraDosCadastrosDaBancaAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <summary>Se a leitura é só da banca que analisa os cadastros. A de pré-análise recebe a recusa da banca que não os lê.</summary>
    public bool SoDaBancaQueAnalisa { get; init; }

    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Guid processoId = RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado);
        AtoAutorizadoDaBanca? ato = await ResolverAsync(context, processoId).ConfigureAwait(false);
        ResultadoDoAcesso resultado = await ResolvedorDoAtoDaBancaDaEtapa.ExigirLeituraAsync(
            context.HttpContext.RequestServices.GetRequiredService<IVerificadorDeAcesso>(), ato, processoId, context.HttpContext.RequestAborted)
            .ConfigureAwait(false);
        DecisaoDoAcessoAoAtoDaBanca.Responder(context, ato, resultado);
    }

    private Task<AtoAutorizadoDaBanca?> ResolverAsync(AuthorizationFilterContext context, Guid processoId)
    {
        ResolvedorDoAtoDaBancaDaEtapa resolvedor = context.HttpContext.RequestServices.GetRequiredService<ResolvedorDoAtoDaBancaDaEtapa>();
        (Guid faseId, Guid etapaId, Guid bancaId) = (RotaDoProcesso.FaseId(context), RotaDoProcesso.EtapaId(context), RotaDoProcesso.BancaId(context));
        CancellationToken cancelamento = context.HttpContext.RequestAborted;
        return SoDaBancaQueAnalisa
            ? resolvedor.ResolverParaAAnaliseAsync(processoId, faseId, etapaId, bancaId, cancelamento)
            : resolvedor.ResolverParaALeituraAsync(processoId, faseId, etapaId, bancaId, cancelamento);
    }
}
