namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

/// <summary>Quanto dura cada entrevista de uma análise.</summary>
/// <param name="DuracaoEmMinutos">A duração, em minutos inteiros a partir de 1.</param>
public sealed record DefinirDuracaoDaEntrevistaRequest(int? DuracaoEmMinutos);
