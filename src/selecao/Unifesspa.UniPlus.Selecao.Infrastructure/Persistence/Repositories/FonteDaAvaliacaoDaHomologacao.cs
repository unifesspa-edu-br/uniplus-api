namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class FonteDaAvaliacaoDaHomologacao(UniPlusDbContext context) : IFonteDaAvaliacaoIniciadaNoLugar
{
    public async Task<IReadOnlyList<AvaliacaoIniciadaNoLugar>> ListarAsync(Guid processoId, CancellationToken cancellationToken = default)
    {
        var itens = await context.DecisoesDaHomologacao.AsNoTracking()
            .Where(d => d.ProcessoSeletivoId == processoId)
            .GroupBy(d => d.ItemDoEdital)
            .Select(g => new { Item = g.Key, Instante = g.Min(d => d.DecididoEm) })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return PorFase(itens.Select(static i => (i.Item, i.Instante)));
    }

    internal static IReadOnlyList<AvaliacaoIniciadaNoLugar> PorFase(IEnumerable<(string Item, DateTimeOffset Instante)> itens) =>
        [.. itens.Select(static i => (Fase: IdentidadeDoItemDoEdital.LugarGravadoNaChave(i.Item)?.TipoFaseOrigemId, i.Instante))
            .Where(static i => i.Fase.HasValue && i.Fase.Value != Guid.Empty)
            .GroupBy(static i => i.Fase!.Value)
            .Select(static g => new AvaliacaoIniciadaNoLugar(LugarDaDecisao.DaFase(g.Key), g.Min(static i => i.Instante)))];
}
