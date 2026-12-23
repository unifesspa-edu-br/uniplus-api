namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Resolve, na configuração vigente do processo, o ato da banca que avalia a classificação.</summary>
public sealed class ResolvedorDoAtoDaBancaDaClassificacao(ConfiguracaoVigenteDoProcesso vigentes, TimeProvider relogio)
{
    /// <summary>O ato da banca na fase, ou nulo se ela não existe ou não avalia a classificação ali.</summary>
    public async Task<AtoAutorizadoDaBanca?> ResolverAsync(Guid processoId, Guid faseId, Guid bancaId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return vigente.IsSuccess
            ? AtoAutorizadoDaBanca.DaClassificacao(vigente.Value!, faseId, bancaId)
            : ResolvedorDoAtoDaBancaDoInep.AusenciaOuFalhaDeLeitura(vigente.Error!);
    }

    /// <summary>As bancas do processo que avaliam a classificação, as mesmas que <see cref="ResolverAsync"/> aceita.</summary>
    internal async Task<Result<IReadOnlyList<ContextoDaBanca>>> ContextosAsync(Guid processoId, CancellationToken cancellationToken) =>
        ContextoDaBanca.Dos(await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false),
            AtoAutorizadoDaBanca.ContextosDaClassificacao);
}
