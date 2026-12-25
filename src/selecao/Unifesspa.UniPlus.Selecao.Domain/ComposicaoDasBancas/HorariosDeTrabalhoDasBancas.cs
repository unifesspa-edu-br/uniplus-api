namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Os períodos em que cada banca trabalha, como a unidade os cadastrou. A banca sem período não tem horário conhecido.</summary>
internal sealed class HorariosDeTrabalhoDasBancas
{
    private readonly Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>> _porBanca;

    private HorariosDeTrabalhoDasBancas(Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>> porBanca) => _porBanca = porBanca;

    /// <summary>Nenhuma banca tem horário conhecido.</summary>
    internal static HorariosDeTrabalhoDasBancas NaoInformados { get; } = new([]);

    internal static HorariosDeTrabalhoDasBancas Dos(IEnumerable<CadastroDaBanca> cadastros) =>
        new(cadastros.ToDictionary(static cadastro => cadastro.Id, static cadastro =>
            (IReadOnlyList<PeriodoDeTrabalho>)[.. cadastro.PeriodosDeTrabalho.Select(static periodo => new PeriodoDeTrabalho(periodo.IniciaEm, periodo.TerminaEm))]));

    /// <summary>Os mesmos horários, com os da banca trocados pelos informados.</summary>
    internal HorariosDeTrabalhoDasBancas ComOsDaBanca(Guid bancaId, IReadOnlyList<PeriodoDeTrabalho> periodos) =>
        new(new(_porBanca) { [bancaId] = periodos });

    /// <summary>Se os períodos informados são os que a banca já tem, em qualquer ordem.</summary>
    internal bool SaoOsDaBanca(Guid bancaId, IEnumerable<PeriodoDeTrabalho> periodos) => Da(bancaId).ToHashSet().SetEquals(periodos);

    /// <summary>
    /// Se as duas bancas trabalham no mesmo instante entre o início e o fim dados; o término de um período não entra nele. Quando uma
    /// delas não tem horário conhecido, não se pode dizer que não coincidem, e a resposta é sim.
    /// </summary>
    internal bool Coincidem(Guid bancaId, Guid outraBancaId, DateTimeOffset inicio, DateTimeOffset? fim)
    {
        IReadOnlyList<PeriodoDeTrabalho> daBanca = Da(bancaId);
        IReadOnlyList<PeriodoDeTrabalho> daOutra = Da(outraBancaId);
        PeriodoDeTrabalho limites = new(inicio, fim ?? DateTimeOffset.MaxValue);
        return daBanca.Count == 0 || daOutra.Count == 0
            || daBanca.Any(periodo => daOutra.Any(outro => TemInstanteEmComum(periodo, outro, limites)));
    }

    private IReadOnlyList<PeriodoDeTrabalho> Da(Guid bancaId) => _porBanca.GetValueOrDefault(bancaId, []);

    private static bool TemInstanteEmComum(params PeriodoDeTrabalho[] periodos) =>
        periodos.Max(static periodo => periodo.Inicio) < periodos.Min(static periodo => periodo.Fim);
}
