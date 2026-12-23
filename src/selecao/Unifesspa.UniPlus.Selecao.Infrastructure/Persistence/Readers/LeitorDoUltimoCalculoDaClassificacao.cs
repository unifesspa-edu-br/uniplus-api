namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê só a linha do cálculo, por projeção: as participações dele são dezenas de milhares.</summary>
public sealed class LeitorDoUltimoCalculoDaClassificacao(UniPlusDbContext dbContext) : ILeitorDoUltimoCalculoDaClassificacao
{
    public Task<UltimoCalculoDaClassificacao?> LerAsync(OcorrenciaDoItemDoEdital item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        return dbContext.CalculosDaClassificacao.AsNoTracking()
            .Where(c => c.ProcessoSeletivoId == item.ProcessoSeletivoId && c.ItemDoEdital == item.ItemDoEdital && c.CicloDoItem == item.CicloDoItem)
            .OrderByDescending(static c => c.NumeroDoCalculo)
            .Select(static c => new UltimoCalculoDaClassificacao(
                c.Id, c.NumeroDoCalculo, c.VersaoConfiguracaoId, c.Situacao, c.ResumoDasEntradas, c.ResumoDoResultado, c.CalculadoEm, c.VersaoDoCalculo))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
