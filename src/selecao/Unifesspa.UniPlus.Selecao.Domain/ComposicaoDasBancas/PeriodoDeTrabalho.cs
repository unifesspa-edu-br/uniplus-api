namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>Um período em que a banca trabalha.</summary>
/// <param name="Inicio">O instante em que a banca começa a trabalhar.</param>
/// <param name="Fim">O instante em que a banca para de trabalhar; ele próprio não entra no período.</param>
public sealed record PeriodoDeTrabalho(DateTimeOffset Inicio, DateTimeOffset Fim);
