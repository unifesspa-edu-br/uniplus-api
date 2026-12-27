namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O último parecer registrado entre as avaliações da decisão.</summary>
public sealed record UltimoParecer(Guid ParecerId, Guid AvaliacaoId, Guid DesignacaoId, Guid BancaId, DateTimeOffset RegistradoEm);
