namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Exige a permissão de publicar os documentos da fase sobre a fase da rota, na unidade que a conduz na versão publicada
/// vigente (ADR-0159). Roda como filtro de autorização, antes do <i>model binding</i> e da resposta guardada pela
/// <c>Idempotency-Key</c>: quem perdeu o acesso não recebe a resposta de um pedido anterior.
/// </summary>
/// <remarks>
/// Processo inexistente, fase que não se resolve e falta de permissão respondem o mesmo <c>404</c> do processo inexistente.
/// Quando a fase se resolve, a identidade incompleta responde <c>401</c> e o impedimento por inscrição no processo,
/// <c>403</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public sealed class ExigePublicarDocumentosDaFaseAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IServiceProvider servicos = context.HttpContext.RequestServices;
        ResultadoDoAcesso acesso = await AcessoAoProcesso.ExigirNaFaseAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(),
            servicos.GetRequiredService<IUnidadeDaFaseNaVersaoVigente>(),
            RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado),
            RotaDoProcesso.FaseId(context),
            PermissaoSelecao.DocumentosDaFasePublicar.Requisito,
            context.HttpContext.RequestAborted).ConfigureAwait(false);

        context.Result = RespostaDoAcesso.Para(
            acesso, () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
    }
}
