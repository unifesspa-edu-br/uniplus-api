namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Identifica o ato que corrigiu diretamente uma publicação.</summary>
public sealed record CorrecaoDoAto(Guid AtoId, string TipoNome, string? Numero, NaturezaDaCorrecao Natureza);
