namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

/// <summary>
/// Os atos da banca sobre a classificação, o parecer e o apontamento de erro, como avaliação iniciada na fase ou na etapa do resultado.
/// A banca trabalha antes de a fase começar, e por isso só conta o ato feito a partir do início que a versão dele declara para o lugar.
/// </summary>
internal sealed class FonteDaAvaliacaoDaClassificacao(UniPlusDbContext context) : IFonteDaAvaliacaoIniciadaNoLugar
{
    public async Task<IReadOnlyList<AvaliacaoIniciadaNoLugar>> ListarAsync(Guid processoId, CancellationToken cancellationToken = default)
    {
        List<AtoDaBancaNoInstante> atos =
        [
            .. await LerPareceresAsync(processoId, cancellationToken).ConfigureAwait(false),
            .. await LerApontamentosAsync(processoId, cancellationToken).ConfigureAwait(false),
        ];
        Guid[] versoes = [.. atos.Select(static a => a.VersaoId).Distinct()];
        if (versoes.Length == 0)
            return [];
        Dictionary<Guid, string?> configuracoes = await context.VersoesConfiguracao.AsNoTracking()
            .Where(v => versoes.Contains(v.Id))
            .ToDictionaryAsync(static v => v.Id, static v => (string?)v.ConfiguracaoCongelada, cancellationToken).ConfigureAwait(false);
        return APartirDoInicio(atos, configuracoes.ToDictionary(static c => c.Key, static c => FasesNoEnvelope.Das(c.Value)));
    }

    private Task<List<AtoDaBancaNoInstante>> LerPareceresAsync(Guid processoId, CancellationToken cancellationToken) =>
        context.PareceresDaClassificacao.AsNoTracking()
            .Where(p => p.ProcessoSeletivoId == processoId)
            .Select(static p => new AtoDaBancaNoInstante(p.ItemDoEdital, p.VersaoConfiguracaoId, p.DecididoEm)).Distinct()
            .ToListAsync(cancellationToken);

    // O apontamento não guarda a versão da configuração: vale a que o cálculo apontado leu.
    private Task<List<AtoDaBancaNoInstante>> LerApontamentosAsync(Guid processoId, CancellationToken cancellationToken) =>
        context.ErrosApontadosNoCalculo.AsNoTracking()
            .Where(a => a.ProcessoSeletivoId == processoId)
            .Join(context.CalculosDaClassificacao, static a => a.CalculoId, static c => c.Id,
                static (a, c) => new AtoDaBancaNoInstante(a.ItemDoEdital, c.VersaoConfiguracaoId, a.ApontadoEm))
            .ToListAsync(cancellationToken);

    /// <summary>Os lugares com ato da banca, sem os atos feitos antes do início do lugar. Sem início declarado, todo ato conta.</summary>
    internal static IReadOnlyList<AvaliacaoIniciadaNoLugar> APartirDoInicio(
        IEnumerable<AtoDaBancaNoInstante> atos, IReadOnlyDictionary<Guid, IReadOnlyList<FaseDaVersaoPublicada>> fasesDasVersoes) =>
        [.. atos.Select(a => (Lugar: LugarDaDecisao.DoItemDoEdital(a.ItemDoEdital), Fases: fasesDasVersoes[a.VersaoId], a.Instante))
            .Where(static a => a.Lugar is not null && !(a.Instante < InicioDo(a.Lugar, a.Fases)))
            .Select(static a => new AvaliacaoIniciadaNoLugar(a.Lugar!, a.Instante)).Distinct()];

    private static DateTimeOffset? InicioDo(LugarDaDecisao lugar, IReadOnlyList<FaseDaVersaoPublicada> fases) =>
        lugar.EtapaProcessoId is { } etapaId
            ? fases.SelectMany(static f => f.Etapas, static (fase, etapa) => (fase, etapa)).Where(par => par.etapa.Id == etapaId)
                .Select(static par => MaisTardio(par.fase.Periodo.Inicio, par.etapa.Periodo.Inicio)).FirstOrDefault()
            : fases.FirstOrDefault(f => f.TipoFaseOrigemId == lugar.TipoFaseOrigemId)?.Periodo.Inicio;

    private static DateTimeOffset? MaisTardio(DateTimeOffset? daFase, DateTimeOffset? daEtapa) =>
        daFase is null || daEtapa > daFase ? daEtapa : daFase;
}

/// <summary>Um instante em que a banca deu parecer ou apontou erro sobre o resultado do item, na versão que o cálculo leu.</summary>
internal sealed record AtoDaBancaNoInstante(string ItemDoEdital, Guid VersaoId, DateTimeOffset Instante);
