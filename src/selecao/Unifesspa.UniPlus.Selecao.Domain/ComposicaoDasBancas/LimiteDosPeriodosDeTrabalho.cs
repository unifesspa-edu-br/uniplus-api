namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O período do cronograma dentro do qual as bancas de uma análise trabalham.</summary>
/// <param name="Periodo">O período da análise; o extremo ausente não limita.</param>
/// <param name="Fuso">O fuso em que a recusa mostra os limites.</param>
internal sealed record LimiteDosPeriodosDeTrabalho(JanelaDeTempo Periodo, TimeZoneInfo Fuso);
