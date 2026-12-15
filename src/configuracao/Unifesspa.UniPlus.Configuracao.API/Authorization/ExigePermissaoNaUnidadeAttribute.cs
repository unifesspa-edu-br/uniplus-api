namespace Unifesspa.UniPlus.Configuracao.API.Authorization;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Exige uma permissão da Configuração na unidade da rota (<c>{unidadeId}</c>), sem herança pela hierarquia (ADR-0078,
/// ADR-0193). Roda como filtro de autorização, antes de o corpo ser interpretado e antes de qualquer leitura: a recusa
/// não depende de o corpo ser válido nem revela se o cadastro existe.
/// </summary>
/// <remarks>
/// Negado e cadastro inexistente respondem o mesmo <c>404</c>, com a mesma mensagem e o mesmo código. O filtro do
/// catálogo (<c>ExigePermissao</c>) não serve a esta permissão porque monta o resource sem unidade, e a concessão de
/// unidade só alcança o resource da própria unidade.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigePermissaoNaUnidadeAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <summary>Nome do parâmetro de rota que traz o identificador da unidade.</summary>
    public const string ParametroDaRota = "unidadeId";

    private readonly PermissaoConfiguracao _permissao;

    /// <summary>Cria a exigência.</summary>
    /// <param name="permissao">Permissão exigida na unidade da rota.</param>
    public ExigePermissaoNaUnidadeAttribute(PermissaoConfiguracao permissao) => _permissao = permissao;

    /// <summary>O tipo do resource decidido, de <see cref="ResourceTiposConfiguracao"/>.</summary>
    public required string ResourceTipo { get; init; }

    /// <summary>
    /// Quem grava a decisão permitida. A ação que lê dado pessoal grava um registro por pessoa lida e, por isso, a
    /// grava ela mesma; o filtro registra só a recusa. Omitido, o filtro registra o desfecho pela política de registro.
    /// </summary>
    public RegistroDaDecisaoPermitida RegistroDaPermitida { get; init; } = RegistroDaDecisaoPermitida.Filtro;

    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IServiceProvider servicos = context.HttpContext.RequestServices;
        ResultadoDoAcesso resultado = await DecidirAsync(
            servicos.GetRequiredService<IVerificadorDeAcesso>(), UnidadeDaRota(context), context.HttpContext.RequestAborted).ConfigureAwait(false);

        context.Result = RespostaDoAcesso.Para(resultado, () => NaoEncontrado(servicos));
    }

    private static Guid UnidadeDaRota(AuthorizationFilterContext context) =>
        context.RouteData.Values.TryGetValue(ParametroDaRota, out object? valor) && Guid.TryParse(valor?.ToString(), out Guid unidadeId)
            ? unidadeId
            : Guid.Empty;

    private static IActionResult NaoEncontrado(IServiceProvider servicos) =>
        Result.Failure(RecusasDoCadastroDeAssinantes.NaoEncontrado).ToActionResult(servicos.GetRequiredService<IDomainErrorMapper>());

    // A rota exige o parâmetro como guid, então um valor que não seja guid nem chega aqui; o guid vazio nunca é unidade e cai na recusa.
    private async Task<ResultadoDoAcesso> DecidirAsync(IVerificadorDeAcesso verificador, Guid unidadeId, CancellationToken cancellationToken)
    {
        Result<ResourceContext> resource = ResourceContext.From(ResourceTipo, ClassificacaoDeProtecao.Pessoal, unidadeId);
        if (unidadeId == Guid.Empty || resource.IsFailure)
        {
            return ResultadoDoAcesso.Negado;
        }

        return RegistroDaPermitida == RegistroDaDecisaoPermitida.Filtro
            ? await verificador.ExigirAsync(_permissao.Requisito, resource.Value, cancellationToken).ConfigureAwait(false)
            : await AvaliarERegistrarRecusaAsync(verificador, resource.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ResultadoDoAcesso> AvaliarERegistrarRecusaAsync(IVerificadorDeAcesso verificador, ResourceContext resource, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso decisao = await verificador.AvaliarAsync(_permissao.Requisito, resource, cancellationToken).ConfigureAwait(false);
        if (decisao is not DecisaoPermitida)
        {
            await verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        }

        return decisao.Resultado;
    }
}

/// <summary>Quem grava a decisão permitida de <see cref="ExigePermissaoNaUnidadeAttribute"/>.</summary>
public enum RegistroDaDecisaoPermitida
{
    /// <summary>O filtro registra o desfecho pela política de registro.</summary>
    Filtro = 0,

    /// <summary>A ação registra a leitura por pessoa; o filtro registra só a recusa, para a decisão não ficar duplicada.</summary>
    Acao = 1,
}
