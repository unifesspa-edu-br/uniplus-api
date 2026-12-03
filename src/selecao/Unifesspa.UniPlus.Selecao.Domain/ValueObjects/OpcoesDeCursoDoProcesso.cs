namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As escolhas de curso e a indicação de lista de espera previstas no edital.</summary>
public sealed record OpcoesDeCursoDoProcesso(int? Numero, bool IndicaCursoDaListaDeEspera);
