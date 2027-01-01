namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>O período de uma sessão com participantes.</summary>
public sealed record HorarioOcupadoDaBanca(Guid BancaId, DateTimeOffset Inicio, DateTimeOffset Fim);
