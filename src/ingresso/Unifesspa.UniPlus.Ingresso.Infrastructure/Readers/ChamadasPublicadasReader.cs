namespace Unifesspa.UniPlus.Ingresso.Infrastructure.Readers;

using Contracts;

using Microsoft.EntityFrameworkCore;

using Persistence;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>Lê as chamadas direto do banco (ADR-0056), sem o filtro de exclusão: a chamada excluída também foi publicada.</summary>
public sealed class ChamadasPublicadasReader(UniPlusDbContext contexto) : IChamadasPublicadasReader
{
    public async Task<IReadOnlyList<ChamadaPublicadaView>> DoProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        var lidas = await contexto.Chamadas
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(c => c.ProcessoSeletivoId == processoSeletivoId)
            .Select(c => new { c.Id, c.Numero, c.FaseChave, c.VersaoConfiguracaoId, c.DataPublicacao, c.PeriodoDeEnvio.Inicio, c.PeriodoDeEnvio.Fim, c.IsDeleted })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return
        [
            .. lidas.Select(static c => new ChamadaPublicadaView(
                c.Id, c.Numero, c.FaseChave.Valor, c.VersaoConfiguracaoId, c.DataPublicacao, c.Inicio, c.Fim, c.IsDeleted)),
        ];
    }
}
