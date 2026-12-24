namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A avaliação que uma banca faz da convocação que recebeu, com o encaminhamento que a trouxe.</summary>
internal sealed class AvaliacaoNaBanca
{
    internal Guid AvaliacaoId { get; init; }
    internal EncaminhamentoDaConvocacao Encaminhamento { get; init; } = null!;

    /// <summary>As avaliações da banca. É o único lugar que diz qual avaliação é de qual banca na agenda.</summary>
    internal static IQueryable<AvaliacaoNaBanca> Da(UniPlusDbContext contexto, Guid bancaId) =>
        from par in Todas(contexto)
        where par.Encaminhamento.BancaId == bancaId
        select par;

    internal static IQueryable<AvaliacaoNaBanca> Todas(UniPlusDbContext contexto) =>
        from avaliacao in contexto.AvaliacoesDaConvocacao
        join encaminhamento in contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
        select new AvaliacaoNaBanca { AvaliacaoId = avaliacao.Id, Encaminhamento = encaminhamento };
}
