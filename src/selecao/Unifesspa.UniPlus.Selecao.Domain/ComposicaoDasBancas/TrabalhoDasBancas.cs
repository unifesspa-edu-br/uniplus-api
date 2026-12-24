namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>Quando as bancas de uma análise trabalham e quanto dura cada entrevista.</summary>
/// <param name="DuracaoDaEntrevista">A duração que vale para a análise; nula enquanto a unidade não a informou.</param>
/// <param name="PeriodosPorBanca">
/// Os períodos de cada banca pedida, em ordem de início; a banca sem período informado tem a lista vazia.
/// </param>
public sealed record TrabalhoDasBancas(
    TimeSpan? DuracaoDaEntrevista,
    IReadOnlyDictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>> PeriodosPorBanca);
