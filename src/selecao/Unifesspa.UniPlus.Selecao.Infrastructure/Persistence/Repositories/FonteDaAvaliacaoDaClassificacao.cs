namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

/// <summary>
/// Os pareceres sobre a classificação como avaliação iniciada na fase ou na etapa do resultado. A banca trabalha antes de a fase começar,
/// e por isso só conta o parecer dado a partir do início que a versão dele declara para o lugar.
/// </summary>
internal sealed class FonteDaAvaliacaoDaClassificacao(UniPlusDbContext context) : IFonteDaAvaliacaoIniciadaNoLugar
{
    public async Task<IReadOnlyList<AvaliacaoIniciadaNoLugar>> ListarAsync(Guid processoId, CancellationToken cancellationToken = default)
    {
        List<PareceresNoInstante> pareceres = await context.PareceresDaClassificacao.AsNoTracking()
            .Where(p => p.ProcessoSeletivoId == processoId)
            .Select(static p => new PareceresNoInstante(p.ItemDoEdital, p.VersaoConfiguracaoId, p.DecididoEm)).Distinct()
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        Guid[] versoes = [.. pareceres.Select(static p => p.VersaoId).Distinct()];
        if (versoes.Length == 0)
            return [];
        Dictionary<Guid, string?> configuracoes = await context.VersoesConfiguracao.AsNoTracking()
            .Where(v => versoes.Contains(v.Id))
            .ToDictionaryAsync(static v => v.Id, static v => (string?)v.ConfiguracaoCongelada, cancellationToken).ConfigureAwait(false);
        return APartirDoInicio(pareceres, configuracoes.ToDictionary(static c => c.Key, static c => FasesNoEnvelope.Das(c.Value)));
    }

    /// <summary>Os lugares com parecer, sem os pareceres dados antes do início do lugar. Sem início declarado, todo parecer conta.</summary>
    internal static IReadOnlyList<AvaliacaoIniciadaNoLugar> APartirDoInicio(
        IEnumerable<PareceresNoInstante> pareceres, IReadOnlyDictionary<Guid, IReadOnlyList<FaseDaVersaoPublicada>> fasesDasVersoes) =>
        [.. pareceres.Select(p => (Lugar: LugarDaDecisao.DoItemDoEdital(p.ItemDoEdital), Fases: fasesDasVersoes[p.VersaoId], p.Instante))
            .Where(static p => p.Lugar is not null && !(p.Instante < InicioDo(p.Lugar, p.Fases)))
            .Select(static p => new AvaliacaoIniciadaNoLugar(p.Lugar!, p.Instante)).Distinct()];

    private static DateTimeOffset? InicioDo(LugarDaDecisao lugar, IReadOnlyList<FaseDaVersaoPublicada> fases) =>
        lugar.EtapaProcessoId is { } etapaId
            ? fases.SelectMany(static f => f.Etapas, static (fase, etapa) => (fase, etapa)).Where(par => par.etapa.Id == etapaId)
                .Select(static par => MaisTardio(par.fase.Periodo.Inicio, par.etapa.Periodo.Inicio)).FirstOrDefault()
            : fases.FirstOrDefault(f => f.TipoFaseOrigemId == lugar.TipoFaseOrigemId)?.Periodo.Inicio;

    private static DateTimeOffset? MaisTardio(DateTimeOffset? daFase, DateTimeOffset? daEtapa) =>
        daFase is null || daEtapa > daFase ? daEtapa : daFase;
}

/// <summary>Um instante em que houve parecer sobre o resultado do item, na versão da configuração que o cálculo leu.</summary>
internal sealed record PareceresNoInstante(string ItemDoEdital, Guid VersaoId, DateTimeOffset Instante);
