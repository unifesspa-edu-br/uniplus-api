namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Resolve os atos da banca de recurso na configuração vigente do processo.</summary>
public sealed class ResolvedorDoAtoDaBancaDeRecurso(ConfiguracaoVigenteDoProcesso vigentes, TimeProvider relogio)
{
    /// <summary>
    /// O ato da banca de recurso na fase, ou nulo quando o processo não existe ou não tem versão vigente, ou quando a banca não
    /// julga recurso nela.
    /// </summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    public async Task<AtoAutorizadoDaBanca?> ResolverAsync(Guid processoId, Guid faseId, Guid bancaId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return vigente.IsSuccess
            ? AtoAutorizadoDaBanca.DoRecurso(vigente.Value!, faseId, bancaId)
            : ResolvedorDoAtoDaBancaDoInep.AusenciaOuFalhaDeLeitura(vigente.Error!);
    }

    internal async Task<Result<IReadOnlyList<ContextoDoAtoDaBanca>>> ContextosAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return ContextoDoAtoDaBanca.DaLeitura(vigente, AtoAutorizadoDaBanca.ContextosDoRecurso);
    }
}
