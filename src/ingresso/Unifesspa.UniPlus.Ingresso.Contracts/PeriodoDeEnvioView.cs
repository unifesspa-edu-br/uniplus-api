namespace Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>Período em que a pessoa convocada envia o que a chamada pede.</summary>
public sealed record PeriodoDeEnvioView(DateTimeOffset Inicio, DateTimeOffset Fim);
