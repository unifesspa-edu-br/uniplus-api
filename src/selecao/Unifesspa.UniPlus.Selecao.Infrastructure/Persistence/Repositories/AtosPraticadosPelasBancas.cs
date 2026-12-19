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
        IQueryable<Guid> etapasEnvio = FasesIniciadasDoProcesso.GeracoesDoProcesso(context, processoId).Select(g => g.EtapaProcessoId);
        IQueryable<Guid> etapasNotas = FasesIniciadasDoProcesso.NotasDoProcesso(context, processoId).Select(l => l.EtapaProcessoId);
        List<Guid> etapas = await etapasEnvio.Union(etapasNotas).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new(decisoes.ToHashSet(), publicacoes.ToHashSet(), envios.ToHashSet(), etapas.ToHashSet());
    }
}
