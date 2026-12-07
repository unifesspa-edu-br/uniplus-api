namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Dados do ato necessários para registrar sua divulgação.</summary>
public sealed record AtoADivulgar(
    Guid AtoId, int? NumeroVersao, string TipoNome, string? Numero, Guid? AtoCorrigidoId, Guid? PublicacaoSubstituidaId, DateOnly DataDoAto);
