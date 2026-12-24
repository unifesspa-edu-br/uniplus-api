namespace Unifesspa.UniPlus.Selecao.API.Authorization;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>
/// Exige ao menos uma das permissões sobre a agenda da banca de etapa da rota, na versão vigente da configuração. As permissões são
/// conferidas na ordem dada, e a primeira que permite é a que abre o acesso e fica na requisição. Ao registro vão só as decisões que valem: a
/// que autorizou, ou as negativas quando nada autoriza. Roda como filtro de autorização, antes de ler o corpo.
/// </summary>
/// <remarks>
/// Em toda rota da agenda só entra quem está designado à banca ou quem agenda pela unidade e indica a banca das pessoas convocadas. O processo ou
/// a banca que não existe, a banca que não recebe pessoas convocadas, o acesso negado e quem só organiza a agenda pela unidade respondem o mesmo
/// <c>404</c> do processo inexistente. O impedimento por inscrição no processo responde <c>403</c>, e nenhuma outra permissão o supera. Toda
/// resposta da rota a partir daqui, inclusive a recusa, sai com <c>no-store</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ExigeAgendaDasBancasAttribute : Attribute, IAsyncAuthorizationFilter, IExigeAutorizacaoAlemDoLogin
{
    /// <summary>Cria a exigência.</summary>
    /// <param name="permissoes">As permissões aceitas, na ordem em que são conferidas.</param>
    public ExigeAgendaDasBancasAttribute(params PermissaoSelecao[] permissoes)
    {
        ArgumentNullException.ThrowIfNull(permissoes);
        Permissoes = permissoes.Length > 0
            ? permissoes
            : throw new ArgumentException("A exigência precisa de ao menos uma permissão.", nameof(permissoes));
    }

    /// <summary>As permissões aceitas, na ordem em que são conferidas.</summary>
    public IReadOnlyList<PermissaoSelecao> Permissoes { get; }

    /// <inheritdoc />
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro do acesso não foi gravado; a borda responde <c>503</c>.</exception>
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IServiceProvider servicos = context.HttpContext.RequestServices;
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        (IReadOnlyList<DecisaoDeAcesso> decisoes, AcessoAAgendaDasBancas? acesso) = await DecidirNoLugarAsync(context).ConfigureAwait(false);
        context.Result = RespostaDoAcesso.Para(DesfechoCombinadoDoAcesso.De(decisoes),
            () => RotaDoProcesso.NaoEncontrado(servicos), () => RotaDoProcesso.Impedido(servicos));
        if (acesso is not null)
        {
            AcessoAAgendaNaRequisicao.Guardar(context.HttpContext, acesso);
        }
    }

    // O lugar que a versão publicada não resolve não tem o que conferir.
    private async Task<(IReadOnlyList<DecisaoDeAcesso> Decisoes, AcessoAAgendaDasBancas? Acesso)> DecidirNoLugarAsync(
        AuthorizationFilterContext context)
    {
        Guid processoId = RotaDoProcesso.Id(context, RotaDoProcesso.ParametroAninhado);
        AtoAutorizadoDaBanca? ato = await context.HttpContext.RequestServices.GetRequiredService<ResolvedorDoAtoDaAgendaDasBancas>()
            .ResolverAsync(processoId, RotaDoProcesso.FaseId(context), RotaDoProcesso.EtapaId(context), RotaDoProcesso.BancaId(context),
                context.HttpContext.RequestAborted).ConfigureAwait(false);
        return ato is null ? ([], null) : await DecidirAsync(context.HttpContext, ato, processoId).ConfigureAwait(false);
    }

    // Quem entrou só para marcar precisa ainda da designação ou da indicação. Permitida, o registro do pedido continua com a permissão de marcar,
    // que nomeia a banca; recusada, vão ao registro e à resposta as negativas da segunda conferência.
    private async Task<(IReadOnlyList<DecisaoDeAcesso> Decisoes, AcessoAAgendaDasBancas? Acesso)> DecidirAsync(
        HttpContext contexto, AtoAutorizadoDaBanca ato, Guid processoId)
    {
        IVerificadorDeAcesso verificador = contexto.RequestServices.GetRequiredService<IVerificadorDeAcesso>();
        IReadOnlyList<DecisaoDeAcesso> decisoes = await AvaliarAsync(verificador, DaRota(ato, processoId), contexto.RequestAborted).ConfigureAwait(false);
        AcessoAAgendaDasBancas? acesso = Permitida(decisoes) is { } abriu ? new(ato, abriu) : null;
        if (acesso?.ParaLerQuemEstaNaBanca(processoId).ToArray() is { Length: > 0 } pedidas)
        {
            IReadOnlyList<DecisaoDeAcesso> daLeitura = await AvaliarAsync(verificador, pedidas, contexto.RequestAborted).ConfigureAwait(false);
            acesso = Permitida(daLeitura) is { } deixouLer ? acesso with { DecisaoDaLeitura = deixouLer } : null;
            decisoes = acesso is null ? daLeitura : decisoes;
        }

        await verificador.RegistrarDesfechoAsync(decisoes, IntencaoDoRegistro.Pedido, contexto.RequestAborted).ConfigureAwait(false);
        return (decisoes, acesso);
    }

    private static DecisaoPermitida? Permitida(IReadOnlyList<DecisaoDeAcesso> decisoes) => decisoes.OfType<DecisaoPermitida>().FirstOrDefault();

    private IEnumerable<(PermissionRequirement Permissao, Result<ResourceContext> Recurso)> DaRota(AtoAutorizadoDaBanca ato, Guid processoId) =>
        Permissoes.Select(permissao => (permissao.Requisito, ato.Recurso(processoId, permissao.Requisito.Sensibilidade)));

    private static async Task<IReadOnlyList<DecisaoDeAcesso>> AvaliarAsync(IVerificadorDeAcesso verificador,
        IEnumerable<(PermissionRequirement Permissao, Result<ResourceContext> Recurso)> pedidas, CancellationToken cancellationToken)
    {
        List<DecisaoDeAcesso> decisoes = [];
        foreach ((PermissionRequirement permissao, Result<ResourceContext> recurso) in pedidas.TakeWhile(_ => PodeConferirAProxima(decisoes)))
        {
            if (recurso.IsSuccess)
            {
                decisoes.Add(await verificador.AvaliarAsync(permissao, recurso.Value!, cancellationToken).ConfigureAwait(false));
            }
        }

        return decisoes;
    }

    private static bool PodeConferirAProxima(List<DecisaoDeAcesso> decisoes) =>
        decisoes.Count == 0 || DesfechoCombinadoDoAcesso.AdmiteOutraPermissao(decisoes[^1].Resultado);
}
