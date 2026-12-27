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
        IQueryable<Guid> decisoes = context.DecisoesDaHomologacao.AsNoTracking().Where(d => d.ProcessoSeletivoId == processoId).Select(d => d.BancaId);
        IQueryable<Guid> pareceres = context.PareceresDaClassificacao.AsNoTracking().Where(p => p.ProcessoSeletivoId == processoId).Select(p => p.BancaId);
        IQueryable<Guid> apontamentos = context.ErrosApontadosNoCalculo.AsNoTracking().Where(a => a.ProcessoSeletivoId == processoId).Select(a => a.BancaId);
        return new(
            await QueAparecemAsync(decisoes, bancas, cancellationToken).ConfigureAwait(false),
            await QueAparecemAsync(pareceres, bancas, cancellationToken).ConfigureAwait(false),
            await QueAparecemAsync(apontamentos, bancas, cancellationToken).ConfigureAwait(false),
            await QueAparecemAsync(BancasDasPublicacoes(processoId), bancas, cancellationToken).ConfigureAwait(false),
            await QueAparecemAsync(BancasDosEnvios(processoId), bancas, cancellationToken).ConfigureAwait(false),
            await EtapasComEnvioOuNotaAsync(processoId, cancellationToken).ConfigureAwait(false),
            await ComRecursoEncaminhadoAsync(processoId, bancas, cancellationToken).ConfigureAwait(false));
    }

    private IQueryable<Guid> BancasDasPublicacoes(Guid processoId) => FasesIniciadasDoProcesso.AtosDoProcesso(context, processoId)
        .Where(a => a.PublicacaoComContexto != null && a.PublicacaoComContexto.Contexto!.BancaId != null)
        .Select(a => a.PublicacaoComContexto!.Contexto!.BancaId!.Value);

    private IQueryable<Guid> BancasDosEnvios(Guid processoId) => FasesIniciadasDoProcesso.GeracoesDoProcesso(context, processoId)
        .Where(g => g.Origem != null && g.Origem.BancaId != Guid.Empty)
        .Select(g => g.Origem!.BancaId);

    private async Task<IReadOnlySet<Guid>> EtapasComEnvioOuNotaAsync(Guid processoId, CancellationToken cancellationToken)
    {
        IQueryable<Guid> etapasEnvio = FasesIniciadasDoProcesso.GeracoesDoProcesso(context, processoId).Select(g => g.EtapaProcessoId);
        IQueryable<Guid> etapasNotas = FasesIniciadasDoProcesso.NotasDoProcesso(context, processoId).Select(l => l.EtapaProcessoId);
        return await etapasEnvio.Union(etapasNotas).ToHashSetAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IReadOnlySet<Guid>> QueAparecemAsync(
        IQueryable<Guid> bancasDosAtos, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken) =>
        await bancasDosAtos.Where(banca => bancas.Contains(banca)).Distinct().ToHashSetAsync(cancellationToken).ConfigureAwait(false);

    // O encaminhamento anterior também conta: a banca que passou o recurso a outra já o recebeu.
    private Task<HashSet<Guid>> ComRecursoEncaminhadoAsync(Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken) =>
        context.EncaminhamentosDoRecurso.AsNoTracking()
            .Where(encaminhamento => encaminhamento.ProcessoSeletivoId == processoId && bancas.Contains(encaminhamento.BancaId))
            .Select(static encaminhamento => encaminhamento.BancaId).ToHashSetAsync(cancellationToken);
}
