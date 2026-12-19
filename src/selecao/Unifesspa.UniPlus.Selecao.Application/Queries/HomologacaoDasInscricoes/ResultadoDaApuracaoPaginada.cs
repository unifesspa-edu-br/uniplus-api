namespace Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;

public sealed record ResultadoDaApuracaoPaginada<TItem>(IReadOnlyList<TItem> Itens,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo, int Total, Guid VersaoRegenteId, int Ciclo, bool ResultadoPublicado);
