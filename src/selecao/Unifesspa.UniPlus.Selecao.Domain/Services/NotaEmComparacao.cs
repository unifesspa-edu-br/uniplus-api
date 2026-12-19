namespace Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record NotaEmComparacao(decimal NotaNaPrecisao, IReadOnlyDictionary<string, decimal> NotaPorArea);
