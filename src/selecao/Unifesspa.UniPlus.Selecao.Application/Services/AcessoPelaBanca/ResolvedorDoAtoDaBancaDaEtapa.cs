namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Resolve, na configuração vigente do processo, o ato da banca de etapa que analisa cadastros. Só a de ato individual os distribui entre as
/// pessoas avaliadoras; a que decide por votação os lê, vota, registra o parecer e devolve pelo ato da leitura.
/// </summary>
public sealed class ResolvedorDoAtoDaBancaDaEtapa(ConfiguracaoVigenteDoProcesso vigentes, TimeProvider relogio)
{
    /// <summary>O ato da banca, ou nulo quando o processo ou a banca não existe nesse lugar ou a banca não distribui cadastros.</summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    public async Task<AtoAutorizadoDaBanca?> ResolverAsync(
        Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await LerAsync(processoId, cancellationToken).ConfigureAwait(false);
        return vigente.IsSuccess
            ? AtoAutorizadoDaBanca.DaAvaliacaoDosCadastros(vigente.Value!, faseId, etapaId, bancaId)
            : ResolvedorDoAtoDaBancaDoInep.AusenciaOuFalhaDeLeitura(vigente.Error!);
    }

    /// <summary>
    /// O ato da banca que lê os cadastros, ou nulo quando o processo ou a banca não existe nesse lugar ou a banca não os analisa.
    /// </summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    public async Task<AtoAutorizadoDaBanca?> ResolverParaALeituraAsync(
        Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await LerAsync(processoId, cancellationToken).ConfigureAwait(false);
        return vigente.IsSuccess
            ? AtoAutorizadoDaBanca.DaLeituraDosCadastros(vigente.Value!, faseId, etapaId, bancaId)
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
