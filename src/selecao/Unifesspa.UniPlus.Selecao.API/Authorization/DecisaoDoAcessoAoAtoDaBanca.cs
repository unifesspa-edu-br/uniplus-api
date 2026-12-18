namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

internal static class DecisaoDoAcessoAoAtoDaBanca
{
    internal static async Task DecidirAsync(AuthorizationFilterContext context, AtoAutorizadoDaBanca? ato, Guid processoId, PermissaoSelecao permissao)
    {
        IServiceProvider servicos = context.HttpContext.RequestServices;
        Result<ResourceContext>? recurso = ato?.Recurso(processoId, permissao.Requisito.Sensibilidade);
        ResultadoDoAcesso resultado = recurso is { IsSuccess: true }
            ? await servicos.GetRequiredService<IVerificadorDeAcesso>()
                .ExigirAsync(permissao.Requisito, recurso.Value!, context.HttpContext.RequestAborted).ConfigureAwait(false)
            : ResultadoDoAcesso.Negado;
        context.Result = RespostaDoAcesso.Para(resultado, () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
        context.HttpContext.Items[AtoDaBancaNaRequisicao.Chave] = ato;
    }
}
