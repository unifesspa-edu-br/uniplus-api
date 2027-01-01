namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>
/// Exige uma permissão da Seleção em ao menos uma das bancas do processo que consultam o INEP, para a rota que lista o que
/// há em todas as edições e por isso não aponta uma edição nem uma banca. A permissão se decide na unidade que conduz a fase
/// de cada banca, com a designação à banca que a permissão declara; quem a tem em alguma banca passa, e cada edição entregue
/// pela ação é decidida de novo, pela banca dela.
/// </summary>
/// <remarks>
/// Processo inexistente, sem versão vigente, sem banca que consulte o INEP ou negado respondem o mesmo <c>404</c> do processo
/// inexistente. A identidade incompleta responde <c>401</c> e o impedimento por inscrição no processo responde <c>403</c>,
/// como em <see cref="ExigeAtoDaBancaAttribute"/>. Roda como filtro de autorização, antes de ler o corpo e os parâmetros da requisição.
/// O pedido entra no registro de acesso como o pedido sobre um só recurso: com a banca que permitiu ou, sem nenhuma que permita, a recusa
/// de cada banca avaliada. O processo sem banca que consulte o INEP não tem recurso a nomear e não gera registro.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeAtoEmAlgumaBancaDoInepAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    private readonly PermissaoSelecao _permissao;

    /// <summary>Cria a exigência.</summary>
    /// <param name="permissao">Permissão exigida em alguma banca do processo que consulta o INEP.</param>
    public ExigeAtoEmAlgumaBancaDoInepAttribute(PermissaoSelecao permissao) => _permissao = permissao;

    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IServiceProvider servicos = context.HttpContext.RequestServices;
        ResultadoDoAcesso resultado = await servicos.GetRequiredService<ResolvedorDoAtoDaBancaDoInep>().ExigirEmAlgumaBancaAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(),
            RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado),
            _permissao,
            context.HttpContext.RequestAborted).ConfigureAwait(false);

        context.Result = RespostaDoAcesso.Para(resultado, () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
    }
}
