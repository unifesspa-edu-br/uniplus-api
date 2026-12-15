namespace Unifesspa.UniPlus.Configuracao.API.Authorization;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ExigeConfigurarOProcessoDaRotaAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin, IOrderedFilter
{
    public int Order => 1;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IServiceProvider servicos = context.HttpContext.RequestServices;
        Guid processoId = context.RouteData.Values.TryGetValue("processoSeletivoId", out object? valor) && Guid.TryParse(valor?.ToString(), out Guid id) ? id : Guid.Empty;
        IVerificadorDeAcesso verificador = servicos.GetRequiredService<IVerificadorDeAcesso>();
        ResultadoDoAcesso resultado = await servicos.GetRequiredService<IAcessoParaConfigurarOProcesso>().ExigirAsync(verificador, processoId, context.HttpContext.RequestAborted).ConfigureAwait(false);
        context.Result = RespostaDoAcesso.Para(resultado, () => NaoEncontrado(servicos));
    }

    private static IActionResult NaoEncontrado(IServiceProvider servicos) =>
        Result.Failure(new DomainError(ListaDeConferenciaErrorCodes.ProcessoNaoEncontrado, "Processo seletivo não encontrado."))
            .ToActionResult(servicos.GetRequiredService<IDomainErrorMapper>());
}
