namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>
/// Exige uma permissão da Seleção sobre o ato da banca que consulta o INEP na edição da rota: o processo, a etapa da nota e a
/// edição dizem a fase e a banca na versão vigente da configuração, e a permissão se decide na unidade que conduz a fase, com
/// a designação à banca que a permissão declara. Roda como filtro de autorização, antes do <i>model binding</i>: a recusa
/// não depende de o corpo ser válido nem de o arquivo ter sido lido.
/// </summary>
/// <remarks>
/// Processo inexistente, sem versão vigente, sem banca única que consulte o INEP na edição ou negado respondem o mesmo
/// <c>404</c> do processo inexistente. A identidade incompleta responde <c>401</c> e o impedimento por inscrição no processo
/// responde <c>403</c>, como em <see cref="ExigePermissaoNoProcessoAttribute"/>. O ato resolvido fica na requisição, e só a ação que o filtro permitiu chega a lê-lo, para o
/// controller levar a versão da configuração ao comando, que a confere de novo depois de bloquear o processo.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeAtoDaBancaAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    private readonly PermissaoSelecao _permissao;

    /// <summary>Cria a exigência.</summary>
    /// <param name="permissao">Permissão exigida no ato da banca na unidade da fase.</param>
    public ExigeAtoDaBancaAttribute(PermissaoSelecao permissao) => _permissao = permissao;

    /// <summary>A permissão que esta exigência confere.</summary>
    public PermissaoSelecao Permissao => _permissao;

    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IServiceProvider servicos = context.HttpContext.RequestServices;
        Guid processoId = RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado);
        AtoAutorizadoDaBanca? ato = await ResolverAsync(context, processoId).ConfigureAwait(false);
        ResultadoDoAcesso resultado = await DecidirAsync(servicos, ato, processoId, context.HttpContext.RequestAborted).ConfigureAwait(false);

        context.Result = RespostaDoAcesso.Para(resultado, () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
        context.HttpContext.Items[AtoDaBancaNaRequisicao.Chave] = ato;
    }

    private static Task<AtoAutorizadoDaBanca?> ResolverAsync(AuthorizationFilterContext context, Guid processoId) =>
        context.HttpContext.RequestServices.GetRequiredService<ResolvedorDoAtoDaBancaDoInep>().ResolverAsync(
            processoId, RotaDoProcesso.EtapaId(context), RotaDoProcesso.Edicao(context), context.HttpContext.RequestAborted);

    private async Task<ResultadoDoAcesso> DecidirAsync(
        IServiceProvider servicos, AtoAutorizadoDaBanca? ato, Guid processoId, CancellationToken cancellationToken)
    {
        Result<ResourceContext>? recurso = ato?.Recurso(processoId, _permissao.Requisito.Sensibilidade);
        return recurso is { IsSuccess: true }
            ? await servicos.GetRequiredService<IVerificadorDeAcesso>()
                .ExigirAsync(_permissao.Requisito, recurso.Value!, cancellationToken).ConfigureAwait(false)
            : ResultadoDoAcesso.Negado;
    }
}
