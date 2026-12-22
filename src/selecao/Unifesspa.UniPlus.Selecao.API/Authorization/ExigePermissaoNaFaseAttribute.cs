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
/// Exige uma permissão da Seleção sobre a fase da rota (<c>{processoSeletivoId}</c> e <c>{faseId}</c>), na unidade que a
/// conduz na versão publicada vigente, e não na dona do processo (ADR-0159).
/// Roda como filtro de autorização, antes do <i>model binding</i>: uma recusa de acesso não pode depender de o corpo ser
/// válido, nem a resposta de um corpo inválido revelar que o processo ou a fase existe.
/// </summary>
/// <remarks>
/// Quem não tem a permissão na unidade da fase, a fase que a versão vigente não resolve e o processo inexistente recebem o
/// mesmo <c>404</c>; a identidade incompleta responde <c>401</c>, e o impedimento por inscrição no processo, <c>403</c>.
/// O filtro só decide o acesso: se a fase admite a operação, quem confere é a própria operação.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigePermissaoNaFaseAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <summary>Cria a exigência.</summary>
    /// <param name="permissao">Permissão exigida na unidade responsável pela fase.</param>
    public ExigePermissaoNaFaseAttribute(PermissaoSelecao permissao) => Permissao = permissao;

    /// <summary>A permissão que esta exigência confere.</summary>
    public PermissaoSelecao Permissao { get; }

    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IServiceProvider servicos = context.HttpContext.RequestServices;
        ResultadoDoAcesso resultado = await AcessoAoProcesso.ExigirNaFaseAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(),
            servicos.GetRequiredService<IUnidadeDaFaseNaVersaoVigente>(),
            RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado),
            RotaDoProcesso.FaseId(context),
            Permissao,
            context.HttpContext.RequestAborted).ConfigureAwait(false);

        context.Result = RespostaDoAcesso.Para(
            resultado, () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
    }
}
