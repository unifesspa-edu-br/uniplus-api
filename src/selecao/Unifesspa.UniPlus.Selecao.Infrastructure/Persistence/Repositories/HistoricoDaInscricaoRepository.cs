namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class HistoricoDaInscricaoRepository(UniPlusDbContext dbContext) : IHistoricoDaInscricaoRepository
{
    public void Adicionar(HistoricoDaResposta historico)
    {
        ArgumentNullException.ThrowIfNull(historico);
        historico.Conferir();
        dbContext.Set<HistoricoDaResposta>().Add(historico);
    }

    public void Adicionar(HistoricoDoDocumento historico)
    {
        ArgumentNullException.ThrowIfNull(historico);
        historico.Conferir();
        dbContext.Set<HistoricoDoDocumento>().Add(historico);
    }
}
