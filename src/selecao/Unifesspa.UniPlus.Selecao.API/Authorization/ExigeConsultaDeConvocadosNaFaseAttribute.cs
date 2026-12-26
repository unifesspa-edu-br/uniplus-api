namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Exige a consulta de convocados na unidade responsável pela fase.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ExigeConsultaDeConvocadosNaFaseAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <inheritdoc />
    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        DomainError recusa = new(ChamadaDoProcessoErrorCodes.NaoEncontrada, "Chamada não encontrada.");
        return RespostaDoResultadoDaChamada.ResponderAsync(context, DecidirAsync(context), recusa);
    }

    private static async Task<ResultadoDoAcesso> DecidirAsync(AuthorizationFilterContext context)
    {
        IAcessoNaFaseDoProcesso acesso = context.HttpContext.RequestServices.GetRequiredService<IAcessoNaFaseDoProcesso>();
        AcessoNaFase decisao = await acesso.ExigirSemEntregarDadoAsync(PermissaoDeConsultarConvocados.Requisito,
            RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado), RotaDoProcesso.FaseId(context),
            context.HttpContext.RequestAborted).ConfigureAwait(false);
        return decisao.Resultado;
    }
}
