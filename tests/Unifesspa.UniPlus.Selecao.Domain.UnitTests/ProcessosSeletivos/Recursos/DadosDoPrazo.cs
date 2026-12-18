namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class DadosDoPrazo
{
    internal static DiasUteisDaLocalidade DiasComCobertura(CoberturaDoCalendarioCongelada? cobertura, TimeZoneInfo fuso) =>
        DiasUteisDaLocalidade.De(CalendarioDiasUteisCongelado.Criar(Guid.NewGuid(), "1", cobertura, [Dia(2, "NACIONAL")]).Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, fuso);

    internal static CoberturaDoCalendarioCongelada Cobertura =>
        CoberturaDoCalendarioCongelada.Criar(new DateOnly(2020, 1, 1), new DateOnly(2035, 12, 31)).Value!;

    internal static DiasUteisDaLocalidade Dias() => DiasUteisDaLocalidade.De(
        CalendarioDiasUteisCongelado.Criar(Guid.NewGuid(), "1", Cobertura, [
            Dia(5, "NACIONAL"), Dia(6, "ESTADUAL", uf: "PA"), Dia(7, "ESTADUAL", uf: "SP"),
            Dia(8, "MUNICIPAL", "1504208", "Marabá", "PA"),
            Dia(9, "MUNICIPAL", "1501402", "Belém", "PA"), Dia(12, "INSTITUCIONAL")]).Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, Fuso());

    internal static DiasUteisDaLocalidade DiasComFeriadoNaTerca() => DiasUteisDaLocalidade.De(
        CalendarioDiasUteisCongelado.Criar(Guid.NewGuid(), "1", Cobertura, [Dia(6, "NACIONAL")]).Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, Fuso());

    internal static DiasUteisDaLocalidade Dias(TimeZoneInfo fuso) => DiasUteisDaLocalidade.De(
        CalendarioDiasUteisCongelado.Criar(Guid.NewGuid(), "1", Cobertura, [Dia(5, "NACIONAL")]).Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, fuso);

    internal static TimeZoneInfo FusoComTransicoesEmDiasUteis()
    {
        TimeZoneInfo.TransitionTime inicio = TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 4);
        TimeZoneInfo.TransitionTime fim = TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 11, 4);
        TimeZoneInfo.AdjustmentRule regra = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), TimeSpan.FromHours(1), inicio, fim);
        return TimeZoneInfo.CreateCustomTimeZone("Transições", TimeSpan.FromHours(-3), "Transições", "Padrão", "Verão", [regra]);
    }

    private static DiaNaoUtilCongelado Dia(int dia, string abrangencia, string? codigo = null, string? nome = null, string? uf = null) =>
        DiaNaoUtilCongelado.Criar(new DateOnly(2026, 1, dia), abrangencia, codigo, nome, uf).Value!;

    internal static TimeZoneInfo Fuso()
    {
        TimeZoneInfo.TransitionTime inicio = TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 1);
        TimeZoneInfo.TransitionTime fim = TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 11, 1);
        TimeZoneInfo.AdjustmentRule regra = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), TimeSpan.FromHours(1), inicio, fim);
        return TimeZoneInfo.CreateCustomTimeZone("Ficticio", TimeSpan.FromHours(-3), "Fictício", "Padrão", "Verão", [regra]);
    }
}
