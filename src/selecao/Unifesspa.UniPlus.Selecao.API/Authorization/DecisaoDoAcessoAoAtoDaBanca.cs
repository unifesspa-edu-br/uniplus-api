namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

internal static class DecisaoDoAcessoAoAtoDaBanca
{
    internal static async Task DecidirAsync(AuthorizationFilterContext context, AtoAutorizadoDaBanca? ato, Guid processoId, PermissaoSelecao permissao, Func<IVerificadorDeAcesso> obterVerificador)
    {
        Result<ResourceContext>? recurso = ato?.Recurso(processoId, permissao.Requisito.Sensibilidade);
        ResultadoDoAcesso resultado = recurso is { IsSuccess: true }
            ? await obterVerificador()
                .ExigirAsync(permissao.Requisito, recurso.Value!, context.HttpContext.RequestAborted).ConfigureAwait(false)
            : ResultadoDoAcesso.Negado;
        Responder(context, ato, resultado);
    }

    /// <summary>Responde a recusa, quando há, e deixa o ato na requisição para a ação que o filtro permitiu.</summary>
    internal static void Responder(AuthorizationFilterContext context, AtoAutorizadoDaBanca? ato, ResultadoDoAcesso resultado)
    {
        IServiceProvider servicos = context.HttpContext.RequestServices;
        context.Result = RespostaDoAcesso.Para(resultado, () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
        context.HttpContext.Items[AtoDaBancaNaRequisicao.Chave] = ato;
    }
}
