namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>Um período em que a banca trabalha.</summary>
/// <param name="NumeroDaChamada">O número da chamada, a partir de 1: obrigatório em fase organizada em chamadas e proibido nas outras.</param>
/// <param name="IniciaEm">O início do período.</param>
/// <param name="TerminaEm">O término, que não entra no período; pode ser o início do seguinte.</param>
public sealed record PeriodoDeTrabalhoRequest(int? NumeroDaChamada, DateTimeOffset? IniciaEm, DateTimeOffset? TerminaEm)
{
    internal static IReadOnlyList<PeriodoDeTrabalhoInformado?>? Informados(IReadOnlyList<PeriodoDeTrabalhoRequest?>? periodos) =>
        periodos?.Select(static periodo => periodo is null
            ? null
            : new PeriodoDeTrabalhoInformado(periodo.NumeroDaChamada, periodo.IniciaEm, periodo.TerminaEm)).ToList();
}
