namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Resolve, na configuração vigente do processo, o ato da banca de etapa sobre os cadastros. Só a de ato individual os distribui entre as
/// pessoas avaliadoras; a que decide por votação os lê, vota, registra o parecer e devolve pelo ato da análise. Ler, assumir e atribuir cadastros
/// existem também na banca de pré-análise.
/// </summary>
public sealed class ResolvedorDoAtoDaBancaDaEtapa(ConfiguracaoVigenteDoProcesso vigentes, TimeProvider relogio)
{
    /// <summary>O ato da banca, ou nulo quando o processo ou a banca não existe nesse lugar ou a banca não avalia cadastros.</summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    public Task<AtoAutorizadoDaBanca?> ResolverAsync(
        Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        NaVigenteAsync(processoId, vigente => AtoAutorizadoDaBanca.DaAvaliacaoDosCadastros(vigente, faseId, etapaId, bancaId), cancellationToken);

    /// <summary>
    /// O ato de assumir ou atribuir um cadastro, que também existe na banca de pré-análise, ou nulo quando o processo ou a banca não existe
    /// nesse lugar ou ninguém assume cadastros nela.
    /// </summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    public Task<AtoAutorizadoDaBanca?> ResolverParaAssumirAsync(
        Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        NaVigenteAsync(processoId, vigente => AtoAutorizadoDaBanca.DeQuemAssumeCadastro(vigente, faseId, etapaId, bancaId), cancellationToken);

    /// <summary>
    /// O ato da banca que lê os cadastros, a que os analisa ou a de pré-análise, ou nulo quando o processo ou a banca não existe nesse lugar ou a
    /// banca não os lê.
    /// </summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    public Task<AtoAutorizadoDaBanca?> ResolverParaALeituraAsync(
        Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        NaVigenteAsync(processoId, vigente => AtoAutorizadoDaBanca.DaLeituraDosCadastros(vigente, faseId, etapaId, bancaId), cancellationToken);

    /// <summary>
    /// O ato da banca que analisa os cadastros, por ato individual ou por votação, ou nulo quando o processo ou a banca não existe nesse lugar ou
    /// a banca não os analisa.
    /// </summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    public Task<AtoAutorizadoDaBanca?> ResolverParaAAnaliseAsync(
        Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        NaVigenteAsync(processoId, vigente => AtoAutorizadoDaBanca.DaAnaliseDosCadastros(vigente, faseId, etapaId, bancaId), cancellationToken);

    private async Task<AtoAutorizadoDaBanca?> NaVigenteAsync(
        Guid processoId, Func<ConfiguracaoVigente, AtoAutorizadoDaBanca?> resolver, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await LerAsync(processoId, cancellationToken).ConfigureAwait(false);
        return vigente.IsSuccess
            ? resolver(vigente.Value!)
            : ResolvedorDoAtoDaBancaDoInep.AusenciaOuFalhaDeLeitura(vigente.Error!);
    }

    /// <summary>
    /// Decide se a pessoa lê os cadastros da banca que <see cref="ResolverParaALeituraAsync"/> resolveu e registra o desfecho. Sem banca, o
    /// pedido é negado sem registro, porque não há recurso a nomear.
    /// </summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public static Task<ResultadoDoAcesso> ExigirLeituraAsync(
        IVerificadorDeAcesso verificador, AtoAutorizadoDaBanca? ato, Guid processoId, CancellationToken cancellationToken) =>
        ato is null
            ? Task.FromResult(ResultadoDoAcesso.Negado)
            : PermissaoDeLerOsCadastros.ExigirAsync(verificador, ato, processoId, cancellationToken);

    /// <summary>As bancas do processo que leem cadastros, as mesmas que <see cref="ResolverParaALeituraAsync"/> aceita.</summary>
    internal async Task<Result<IReadOnlyList<ContextoDaBanca>>> ContextosDaLeituraAsync(Guid processoId, CancellationToken cancellationToken) =>
        ContextoDaBanca.Dos(await LerAsync(processoId, cancellationToken).ConfigureAwait(false), AtoAutorizadoDaBanca.ContextosDaLeituraDosCadastros);

    private Task<Result<ConfiguracaoVigente>> LerAsync(Guid processoId, CancellationToken cancellationToken) =>
        vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken);
}
