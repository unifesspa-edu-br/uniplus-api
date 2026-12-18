namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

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

    internal async Task<Result<IReadOnlyList<ContextoDaHomologacao>>> ContextosAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return vigente.Error!.Code.EndsWith(".VigenteAusente", StringComparison.Ordinal)
                ? Result<IReadOnlyList<ContextoDaHomologacao>>.Success([])
                : Result<IReadOnlyList<ContextoDaHomologacao>>.Failure(vigente.Error!);
        }

        return Result<IReadOnlyList<ContextoDaHomologacao>>.Success(ContextosDaHomologacao(vigente.Value!));
    }

    private static IReadOnlyList<ContextoDaHomologacao> ContextosDaHomologacao(ConfiguracaoVigente vigente)
    {
        ConfiguracaoPublicada configuracao = vigente.Configuracao;
        IReadOnlyCollection<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        IReadOnlyList<AtoAutorizadoDaBanca> atos = AtoAutorizadoDaBanca.ContextosDaHomologacao(vigente);
        return [.. atos.Select(ato => MontarContexto(configuracao, fases, ato))
            .OrderBy(c => c.Ordem).ThenBy(c => c.Rotulo, StringComparer.Ordinal).ThenBy(c => c.Posicao).ThenBy(c => c.Ato.Vinculos.BancaId)];
    }

    private static ContextoDaHomologacao MontarContexto(
        ConfiguracaoPublicada configuracao, IReadOnlyCollection<FaseCronograma> fases, AtoAutorizadoDaBanca ato)
    {
        FaseCronograma fase = fases.First(f => f.Id == ato.Fase.FaseId);
        IEnumerable<BancaDeclarada> declaradas = fase.Declaracao().Bancas.Declaradas;
        if (ato.Vinculos.EtapaId is { } etapaId)
            declaradas = configuracao.Avaliacao.Etapas.First(e => e.Id == etapaId).Declaracao().Bancas.Declaradas;
        ChaveLocal chave = ato.Vinculos.EtapaId is { } id
            ? configuracao.Avaliacao.Etapas.First(e => e.Id == id).Bancas.First(b => b.Id == ato.Vinculos.BancaId).Chave
            : fase.BancasRequeridas.First(b => b.Id == ato.Vinculos.BancaId).Chave;
        BancaDeclarada banca = declaradas.First(b => b.Chave == chave);
        return new ContextoDaHomologacao(ato, fase.Ordem, banca.Tipo.Codigo.Rotulo(), banca.PosicaoNoTipo, banca.Citacao);
    }
}

internal sealed record ContextoDaHomologacao(AtoAutorizadoDaBanca Ato, int Ordem, string Rotulo, int Posicao, string Citacao);
