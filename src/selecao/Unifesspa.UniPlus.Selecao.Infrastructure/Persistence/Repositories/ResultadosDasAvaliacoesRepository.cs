namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class ResultadosDasAvaliacoesRepository(UniPlusDbContext contexto) : IResultadosDasAvaliacoesRepository
{
    public void AdicionarVarios(IReadOnlyCollection<ResultadoDaAvaliacao> resultados)
    {
        ArgumentNullException.ThrowIfNull(resultados);
        contexto.ResultadosDasAvaliacoes.AddRange(resultados);
    }

    public Task<bool> NaoConcluiuOEnvioAsync(Guid inscricaoId, Guid convocacaoId, CancellationToken cancellationToken) =>
        contexto.ResultadosDasAvaliacoes.AnyAsync(
            resultado => resultado.InscricaoId == inscricaoId && resultado.ConvocacaoId == convocacaoId
                && resultado.Origem == OrigemDoResultadoDaAvaliacao.SemEnvio,
            cancellationToken);

    public async Task<IReadOnlyList<ResultadoPublicadoDaAvaliacao>> ListarDoAtoAsync(
        Guid processoSeletivoId, Guid atoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        await ObterPreliminarAsync(processoSeletivoId, atoId, cancellationToken).ConfigureAwait(false);

        return await ListarLinhasDoAtoAsync(atoId, inscricaoIds, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ResultadoPublicadoDaAvaliacao>> ListarDaInscricaoAsync(
        Guid processoSeletivoId, Guid inscricaoId, CancellationToken cancellationToken)
    {
        List<ResultadoPublicadoDaAvaliacao> lidos = await ComParecerDaInscricao(processoSeletivoId, inscricaoId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        lidos.AddRange(await SemEnvioDaInscricao(processoSeletivoId, inscricaoId).ToListAsync(cancellationToken).ConfigureAwait(false));
        return lidos;
    }

    private IQueryable<ResultadoPublicadoDaAvaliacao> ComParecerDaInscricao(Guid processoSeletivoId, Guid inscricaoId) =>
        from resultado in contexto.ResultadosDasAvaliacoes.AsNoTracking()
        join ato in contexto.AtosDoProcesso on resultado.AtoId equals ato.Id
        join avaliacao in contexto.AvaliacoesDaConvocacao on resultado.AvaliacaoId equals avaliacao.Id
        join encaminhamento in contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
        where ato.ProcessoSeletivoId == processoSeletivoId && encaminhamento.InscricaoId == inscricaoId
        select new ResultadoPublicadoDaAvaliacao(resultado.AtoId, inscricaoId, resultado.Origem,
            new AvaliacaoComParecerPublicado(avaliacao.Id, encaminhamento.BancaId, resultado.ParecerId!.Value));

    private IQueryable<ResultadoPublicadoDaAvaliacao> SemEnvioDaInscricao(Guid processoSeletivoId, Guid inscricaoId) =>
        from resultado in contexto.ResultadosDasAvaliacoes.AsNoTracking()
        join ato in contexto.AtosDoProcesso on resultado.AtoId equals ato.Id
        where ato.ProcessoSeletivoId == processoSeletivoId && resultado.InscricaoId == inscricaoId
        select new ResultadoPublicadoDaAvaliacao(resultado.AtoId, inscricaoId, resultado.Origem, null);

    private async Task<PublicacaoDoItemDoEdital> ObterPreliminarAsync(Guid processoSeletivoId, Guid atoId, CancellationToken cancellationToken)
    {
        AtoDoProcesso? ato = await contexto.AtosDoProcesso.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == atoId && a.ProcessoSeletivoId == processoSeletivoId, cancellationToken)
            .ConfigureAwait(false);

        return ato?.PublicacaoComContexto is { Contexto: not null, Item.Papel: PapelDaPublicacaoPrevista.Preliminar } publicacao
            ? publicacao
            : throw new InvalidOperationException($"O ato {atoId} não é um preliminar da chamada no processo {processoSeletivoId}.");
    }

    // São duas consultas porque o índice por ato de cada tipo de resultado só tem as linhas dele.
    private async Task<IReadOnlyList<ResultadoPublicadoDaAvaliacao>> ListarLinhasDoAtoAsync(
        Guid atoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        if (inscricaoIds.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. inscricaoIds];
        List<ResultadoPublicadoDaAvaliacao> comParecer =
            await ComParecer(atoId, ids).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<ResultadoPublicadoDaAvaliacao> semEnvio =
            await SemEnvio(atoId, ids).ToListAsync(cancellationToken).ConfigureAwait(false);

        return [.. comParecer.Concat(semEnvio).OrderBy(static r => r.InscricaoId).ThenBy(static r => r.Avaliacao?.AvaliacaoId)];
    }

    private IQueryable<ResultadoPublicadoDaAvaliacao> ComParecer(Guid atoId, Guid[] inscricaoIds) =>
        from resultado in contexto.ResultadosDasAvaliacoes.AsNoTracking()
        join avaliacao in contexto.AvaliacoesDaConvocacao on resultado.AvaliacaoId equals avaliacao.Id
        join encaminhamento in contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
        where resultado.AtoId == atoId && inscricaoIds.Contains(encaminhamento.InscricaoId)
        select new ResultadoPublicadoDaAvaliacao(resultado.AtoId, encaminhamento.InscricaoId, resultado.Origem,
            new AvaliacaoComParecerPublicado(avaliacao.Id, encaminhamento.BancaId, resultado.ParecerId!.Value));

    private IQueryable<ResultadoPublicadoDaAvaliacao> SemEnvio(Guid atoId, Guid[] inscricaoIds) =>
        from resultado in contexto.ResultadosDasAvaliacoes.AsNoTracking()
        where resultado.AtoId == atoId && resultado.InscricaoId.HasValue
        let inscricaoId = resultado.InscricaoId!.Value
        where inscricaoIds.Contains(inscricaoId)
        select new ResultadoPublicadoDaAvaliacao(resultado.AtoId, inscricaoId, resultado.Origem, null);
}
