namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Resolve, na configuração vigente do processo, o ato da banca de etapa em que cada cadastro fica com uma pessoa.</summary>
public sealed class ResolvedorDoAtoDaBancaDaEtapa(ConfiguracaoVigenteDoProcesso vigentes, TimeProvider relogio)
{
    /// <summary>O ato da banca, ou nulo quando o processo ou a banca não existe nesse lugar ou a banca não avalia cadastros.</summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    public Task<AtoAutorizadoDaBanca?> ResolverAsync(
        Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        NaVigenteAsync(processoId, vigente => AtoAutorizadoDaBanca.DaAvaliacaoDosCadastros(vigente, faseId, etapaId, bancaId), cancellationToken);

    /// <summary>
    /// O ato de assumir um cadastro, que também existe na banca de pré-análise, ou nulo quando o processo ou a banca não existe nesse lugar ou
    /// ninguém assume cadastros nela.
    /// </summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    public Task<AtoAutorizadoDaBanca?> ResolverParaAssumirAsync(
        Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        NaVigenteAsync(processoId, vigente => AtoAutorizadoDaBanca.DeQuemAssumeCadastro(vigente, faseId, etapaId, bancaId), cancellationToken);

    private async Task<AtoAutorizadoDaBanca?> NaVigenteAsync(
        Guid processoId, Func<ConfiguracaoVigente, AtoAutorizadoDaBanca?> resolver, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return vigente.IsSuccess
            ? resolver(vigente.Value!)
            : ResolvedorDoAtoDaBancaDoInep.AusenciaOuFalhaDeLeitura(vigente.Error!);
    }
}
