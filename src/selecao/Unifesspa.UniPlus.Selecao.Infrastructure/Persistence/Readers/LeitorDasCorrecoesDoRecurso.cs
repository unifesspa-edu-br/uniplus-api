namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class LeitorDasCorrecoesDoRecurso(UniPlusDbContext dbContext) : ILeitorDasCorrecoesDoRecurso
{
    public Task<int> ContarPorAplicarAsync(Guid processoSeletivoId, CancellationToken cancellationToken) =>
        PorAplicar(processoSeletivoId).CountAsync(cancellationToken);

    public async Task<PaginaDasDecisoesPorAplicar> ListarPorAplicarAsync(Guid processoSeletivoId, PedidoDaPaginaEmMemoria pagina, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pagina);
        OrderedKeysetPage<DecisaoDeRecurso> lida = await OrderedKeysetCursor.ApplyAsync(PorAplicar(processoSeletivoId), Ordem(processoSeletivoId),
            pagina.AfterSortKey, pagina.AfterId, pagina.Limit, pagina.Direction, cancellationToken).ConfigureAwait(false);
        return new([.. lida.Items.Select(static d => new DecisaoPorAplicar(d.Id, d.JulgamentoId, d.DecididaEm))], lida.Previous, lida.Next);
    }

    private IQueryable<DecisaoDeRecurso> PorAplicar(Guid processoSeletivoId) =>
        (from decisao in dbContext.Set<DecisaoDeRecurso>().AsNoTracking()
         join julgamento in dbContext.Set<JulgamentoDeRecurso>() on decisao.JulgamentoId equals julgamento.Id
         where julgamento.ProcessoSeletivoId == processoSeletivoId
             && dbContext.Set<NotaDaProposta>().Any(nota => nota.PropostaId == decisao.PropostaId)
             && !dbContext.Set<DecisaoComNotaProcessada>().Any(processada => processada.DecisaoId == decisao.Id)
         select decisao);

    private static KeysetSort<DecisaoDeRecurso> Ordem(Guid processoSeletivoId) => new(
        [KeysetSortColumn<DecisaoDeRecurso>.For("decididaEm", static d => d.DecididaEm, static d => InstanteDoCursor.Escrever(d.DecididaEm))],
        static (partes, id) => new { DecididaEm = InstanteDoCursor.Ler(partes[0]), Id = id },
        CondicoesDoFiltro.De(ParteDoFiltro.De(processoSeletivoId.ToString("D"))));
}
