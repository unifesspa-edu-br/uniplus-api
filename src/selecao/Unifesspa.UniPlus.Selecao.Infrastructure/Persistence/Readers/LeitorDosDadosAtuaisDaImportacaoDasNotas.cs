namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê numa só ida ao banco o último instante de cada registro da importação das notas de uma etapa.</summary>
public sealed class LeitorDosDadosAtuaisDaImportacaoDasNotas(UniPlusDbContext dbContext) : ILeitorDosDadosAtuaisDaImportacaoDasNotas
{
    public async Task<DadosAtuaisDaImportacaoDasNotas> LerAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, DateTimeOffset fimDasInscricoes, CancellationToken cancellationToken = default)
    {
        UltimosRegistros lidos = await ConsultaDos(processoSeletivoId, etapaProcessoId)
            .SingleAsync(cancellationToken).ConfigureAwait(false);
        return new(MaisRecente(lidos.Importado, lidos.Recebido), lidos.Decidido, lidos.Gerado, fimDasInscricoes);
    }

    private IQueryable<UltimosRegistros> ConsultaDos(Guid processoSeletivoId, Guid etapaProcessoId)
    {
        IQueryable<LoteDeNotasDoEnem> lotes = dbContext.LotesDeNotasDoEnem
            .Where(l => l.ProcessoSeletivoId == processoSeletivoId && l.EtapaProcessoId == etapaProcessoId);
        IQueryable<GeracaoDeEnvioAoInep> envios = dbContext.GeracoesDeEnvioAoInep
            .Where(g => g.ProcessoSeletivoId == processoSeletivoId && g.EtapaProcessoId == etapaProcessoId);
        IQueryable<RecebimentoDeParteDoEnvio> recebimentos = RecebimentosDos(envios);
        IQueryable<DecisaoDoConflitoDoInep> decisoes = DecisoesDos(lotes);
        return dbContext.ProcessosSeletivos.AsNoTracking().Where(p => p.Id == processoSeletivoId)
            .Select(_ => new UltimosRegistros(
                lotes.Max(static l => (DateTimeOffset?)l.ImportadoEm),
                recebimentos.Max(static r => (DateTimeOffset?)r.RecebidoEm),
                decisoes.Max(static d => (DateTimeOffset?)d.DecididoEm),
                envios.Max(static g => (DateTimeOffset?)g.GeradoEm)));
    }

    private IQueryable<RecebimentoDeParteDoEnvio> RecebimentosDos(IQueryable<GeracaoDeEnvioAoInep> envios)
    {
        IQueryable<RecebimentoDeParteDoEnvio> recebimentos = dbContext.RecebimentosDePartesDoEnvio;
        return recebimentos.Where(r => envios.Any(g => g.Id == r.GeracaoDeEnvioId));
    }

    private IQueryable<DecisaoDoConflitoDoInep> DecisoesDos(IQueryable<LoteDeNotasDoEnem> lotes)
    {
        IQueryable<OcorrenciaDoLoteDeNotas> ocorrencias = dbContext.OcorrenciasDoLoteDeNotas;
        IQueryable<DecisaoDoConflitoDoInep> decisoes = dbContext.DecisoesDoConflitoDoInep;
        return decisoes.Where(d => ocorrencias.Any(o => o.Id == d.OcorrenciaId && lotes.Any(l => l.Id == o.LoteId)));
    }

    // O mesmo arquivo pode ser recebido em outra parte sem gerar outra importação: contam os dois registros.
    private static DateTimeOffset? MaisRecente(DateTimeOffset? primeiro, DateTimeOffset? segundo) =>
        primeiro is null || segundo > primeiro ? segundo : primeiro;

    private sealed record UltimosRegistros(
        DateTimeOffset? Importado, DateTimeOffset? Recebido, DateTimeOffset? Decidido, DateTimeOffset? Gerado);
}
