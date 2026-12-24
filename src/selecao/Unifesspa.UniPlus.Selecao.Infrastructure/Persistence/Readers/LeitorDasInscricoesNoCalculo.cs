namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using System.Collections.Frozen;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As causas saem do banco já sem repetição: a mesma edição do ENEM aparece em cada curso que a pessoa escolheu.</summary>
public sealed class LeitorDasInscricoesNoCalculo(UniPlusDbContext dbContext) : ILeitorDasInscricoesNoCalculo
{
    public async Task<IReadOnlyList<InscricaoComCausas>> ListarAsync(Guid calculoId, Guid? inscricaoId = null, CancellationToken cancellationToken = default)
    {
        List<InscricaoNoCalculo> inscricoes = await DoCalculo(calculoId, inscricaoId).AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        List<CausaLida> causas = await SemResultado(calculoId, inscricaoId).Union(PelasRegras(calculoId, inscricaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        ILookup<Guid, CausaDaEliminacao> porInscricao = causas.ToLookup(static c => c.InscricaoId, static c => new CausaDaEliminacao(c.Situacao, c.Posicao));
        return [.. inscricoes.Select(i => new InscricaoComCausas(i, porInscricao[i.InscricaoId].ToFrozenSet()))];
    }

    private IQueryable<InscricaoNoCalculo> DoCalculo(Guid calculoId, Guid? inscricaoId)
    {
        IQueryable<InscricaoNoCalculo> doCalculo = dbContext.InscricoesNoCalculo.Where(i => i.CalculoId == calculoId);
        return inscricaoId is { } pedida ? doCalculo.Where(i => i.InscricaoId == pedida) : doCalculo;
    }

    private IQueryable<CausaLida> SemResultado(Guid calculoId, Guid? inscricaoId) =>
        EdicoesDeQuemFoiEliminado(calculoId, inscricaoId, SituacaoDaEdicaoComparada.SemResultado)
            .Select(static e => new CausaLida { InscricaoId = e.InscricaoId, Situacao = e.Situacao, Posicao = null });

    // A regra de falta também atinge a edição sem resultado, mas a causa que se informa é não ter resultado.
    private IQueryable<CausaLida> PelasRegras(Guid calculoId, Guid? inscricaoId) =>
        EdicoesDeQuemFoiEliminado(calculoId, inscricaoId, SituacaoDaEdicaoComparada.Eliminada)
            .SelectMany(static e => e.Eliminacoes, static (e, eliminacao) => new CausaLida
            {
                InscricaoId = e.InscricaoId,
                Situacao = e.Situacao,
                Posicao = eliminacao.PosicaoDaRegra,
            });

    private IQueryable<EdicaoComparadaNaNota> EdicoesDeQuemFoiEliminado(Guid calculoId, Guid? inscricaoId, SituacaoDaEdicaoComparada situacao)
    {
        IQueryable<InscricaoNoCalculo> eliminadas = DoCalculo(calculoId, inscricaoId)
            .Where(static i => i.Sentido == SentidoDoMotivo.Desfavoravel);
        return dbContext.EdicoesComparadasNaNota.AsNoTracking()
            .Where(e => e.CalculoId == calculoId && e.Situacao == situacao && eliminadas.Any(i => i.InscricaoId == e.InscricaoId));
    }

    private sealed record CausaLida
    {
        public Guid InscricaoId { get; init; }
        public SituacaoDaEdicaoComparada Situacao { get; init; }
        public int? Posicao { get; init; }
    }
}
