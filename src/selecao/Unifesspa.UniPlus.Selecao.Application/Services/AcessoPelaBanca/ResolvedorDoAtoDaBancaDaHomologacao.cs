namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Resolve os atos de homologação na configuração vigente do processo.</summary>
public sealed class ResolvedorDoAtoDaBancaDaHomologacao(ConfiguracaoVigenteDoProcesso vigentes, TimeProvider relogio)
{
    /// <summary>Resolve o ato da banca e da fase, ou nulo se não existe.</summary>
    public async Task<AtoAutorizadoDaBanca?> ResolverAsync(Guid processoId, Guid faseId, Guid bancaId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return vigente.IsSuccess
            ? AtoAutorizadoDaBanca.DaHomologacao(vigente.Value!, faseId, bancaId)
            : ResolvedorDoAtoDaBancaDoInep.AusenciaOuFalhaDeLeitura(vigente.Error!);
    }

    internal async Task<Result<IReadOnlyList<BancaComAtoAutorizado>>> ContextosAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return BancaComAtoAutorizado.DaLeitura(vigente, AtoAutorizadoDaBanca.ContextosDaHomologacao);
    }
}
