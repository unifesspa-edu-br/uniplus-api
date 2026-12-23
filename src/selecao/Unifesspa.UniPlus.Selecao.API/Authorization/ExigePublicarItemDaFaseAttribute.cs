namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Exige a permissão de publicar os documentos da fase sobre a publicação prevista da rota, na unidade que conduz a fase
/// dela na versão publicada vigente (ADR-0159). Roda como filtro de autorização, antes do <i>model binding</i> e da
/// resposta guardada pela <c>Idempotency-Key</c>: quem perdeu o acesso não recebe a resposta de um pedido anterior.
/// </summary>
/// <remarks>
/// Processo inexistente, publicação que a versão não declara, fase que não se resolve e falta de permissão respondem o
/// mesmo <c>404</c>. Quando a fase se resolve, a identidade incompleta responde <c>401</c> e o impedimento por inscrição no processo, <c>403</c>. O
/// comando confere o acesso de novo depois de bloquear o processo, porque a concessão ou a versão publicada podem mudar enquanto
/// o pedido espera o bloqueio.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigePublicarItemDaFaseAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IServiceProvider servicos = context.HttpContext.RequestServices;
        ResultadoDoAcesso acesso = await AcessoAPublicacaoDaFase.DecidirAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(),
            servicos.GetRequiredService<IUnidadeDaFaseNaVersaoVigente>(),
            RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado),
            RotaDoProcesso.ItemPrevistoId(context),
            context.HttpContext.RequestAborted).ConfigureAwait(false);

        context.Result = RespostaDoAcesso.Para(acesso, () => NaoEncontrada(servicos), () => RotaDoProcesso.Impedido(servicos));
    }

    private static IActionResult NaoEncontrada(IServiceProvider servicos) =>
        Result.Failure(AcessoAPublicacaoDaFase.PublicacaoPrevistaNaoEncontrada)
            .ToActionResult(servicos.GetRequiredService<IDomainErrorMapper>());
}
