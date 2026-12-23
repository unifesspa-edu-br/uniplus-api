namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Resolve, na configuração vigente do processo, o ato da banca de etapa que distribui cadastros entre as pessoas avaliadoras.</summary>
public sealed class ResolvedorDoAtoDaBancaDaEtapa(ConfiguracaoVigenteDoProcesso vigentes, TimeProvider relogio)
{
    /// <summary>O ato da banca, ou nulo quando o processo ou a banca não existe nesse lugar ou a banca não distribui cadastros.</summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    public async Task<AtoAutorizadoDaBanca?> ResolverAsync(
        Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return vigente.IsSuccess
            ? AtoAutorizadoDaBanca.DaAvaliacaoDosCadastros(vigente.Value!, faseId, etapaId, bancaId)
            : ResolvedorDoAtoDaBancaDoInep.AusenciaOuFalhaDeLeitura(vigente.Error!);
    }

    /// <summary>As bancas do processo que distribuem cadastros, as mesmas que <see cref="ResolverAsync"/> aceita.</summary>
    internal async Task<Result<IReadOnlyList<ContextoDaBanca>>> ContextosAsync(Guid processoId, CancellationToken cancellationToken) =>
        ContextoDaBanca.Dos(await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false),
            AtoAutorizadoDaBanca.ContextosDaAvaliacaoDosCadastros);
}
