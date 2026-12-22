namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Quem enviou a inscrição e quando, para os registros de histórico que o envio grava (ADR-0141).</summary>
/// <param name="Conta">O identificador da conta da pessoa candidata no login.</param>
public sealed record AutoriaDoEnvio(Guid InscricaoId, string Conta, DateTimeOffset Instante);
