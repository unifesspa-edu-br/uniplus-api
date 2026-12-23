namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

internal sealed class AtosPraticadosPelasBancas(UniPlusDbContext context) : IAtosPraticadosPelasBancas
{
    public async Task<AtosDasBancas> LerAsync(Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken)
    {
        if (bancas.Count == 0) return AtosDasBancas.Nenhum;
        List<Guid> decisoes = await context.DecisoesDaHomologacao.AsNoTracking()
            .Where(d => d.ProcessoSeletivoId == processoId && bancas.Contains(d.BancaId))
            .Select(d => d.BancaId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        List<Guid> publicacoes = await FasesIniciadasDoProcesso.AtosDoProcesso(context, processoId)
            .Where(a => a.PublicacaoComContexto != null && a.PublicacaoComContexto.Contexto!.BancaId != null && bancas.Contains(a.PublicacaoComContexto.Contexto.BancaId.Value))
            .Select(a => a.PublicacaoComContexto!.Contexto!.BancaId!.Value).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        List<Guid> envios = await FasesIniciadasDoProcesso.GeracoesDoProcesso(context, processoId)
            .Where(g => g.Origem != null && g.Origem.BancaId != Guid.Empty && bancas.Contains(g.Origem.BancaId))
            .Select(g => g.Origem!.BancaId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        return new(decisoes.ToHashSet(), publicacoes.ToHashSet(), envios.ToHashSet(),
            await EtapasComEnvioOuNotaDoInepAsync(processoId, cancellationToken).ConfigureAwait(false),
            await ComRecursoEncaminhadoAsync(processoId, bancas, cancellationToken).ConfigureAwait(false));
    }

    private Task<HashSet<Guid>> EtapasComEnvioOuNotaDoInepAsync(Guid processoId, CancellationToken cancellationToken)
    {
        IQueryable<Guid> comEnvio = FasesIniciadasDoProcesso.GeracoesDoProcesso(context, processoId).Select(static g => g.EtapaProcessoId);
        IQueryable<Guid> comNota = FasesIniciadasDoProcesso.NotasDoProcesso(context, processoId).Select(static l => l.EtapaProcessoId);
        return comEnvio.Union(comNota).ToHashSetAsync(cancellationToken);
    }

    // O encaminhamento anterior também conta: a banca que passou o recurso a outra já o recebeu.
    private Task<HashSet<Guid>> ComRecursoEncaminhadoAsync(Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken) =>
        context.EncaminhamentosDoRecurso.AsNoTracking()
            .Where(encaminhamento => encaminhamento.ProcessoSeletivoId == processoId && bancas.Contains(encaminhamento.BancaId))
            .Select(static encaminhamento => encaminhamento.BancaId).ToHashSetAsync(cancellationToken);
}
