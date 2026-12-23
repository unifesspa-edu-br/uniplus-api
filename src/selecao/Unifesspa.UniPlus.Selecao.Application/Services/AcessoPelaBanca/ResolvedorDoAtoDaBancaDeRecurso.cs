namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Resolve os atos das bancas de recurso na configuração vigente do processo.</summary>
public sealed class ResolvedorDoAtoDaBancaDeRecurso(
    ConfiguracaoVigenteDoProcesso vigentes, IJulgamentosDeRecurso julgamentos, TimeProvider relogio)
{
    /// <summary>Resolve o ato de julgar recurso da banca na fase, ou nulo se não existe.</summary>
    public async Task<AtoAutorizadoDaBanca?> ResolverAsync(Guid processoId, Guid faseId, Guid bancaId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        IReadOnlySet<Guid> comRecursoPendente = await julgamentos
            .ListarBancasComRecursoPendenteAsync(processoId, cancellationToken).ConfigureAwait(false);
        return vigente.Match(
            lida => AtoAutorizadoDaBanca.DoRecurso(lida, comRecursoPendente, faseId, bancaId),
            ResolvedorDoAtoDaBancaDoInep.AusenciaOuFalhaDeLeitura);
    }

    internal async Task<Result<IReadOnlyList<ContextoDoAtoDaBanca>>> ContextosAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        IReadOnlySet<Guid> comRecursoPendente = await julgamentos
            .ListarBancasComRecursoPendenteAsync(processoId, cancellationToken).ConfigureAwait(false);
        return ContextoDoAtoDaBanca.DaLeitura(vigente, lida => AtoAutorizadoDaBanca.ContextosDoRecurso(lida, comRecursoPendente));
    }
}
