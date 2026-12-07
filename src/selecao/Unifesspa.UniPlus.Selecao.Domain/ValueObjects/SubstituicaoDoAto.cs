namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Identifica o ato que substituiu uma publicação em novo ciclo.</summary>
public sealed record SubstituicaoDoAto(Guid AtoId, string TipoNome, string? Numero, DateOnly DataDoAto);
