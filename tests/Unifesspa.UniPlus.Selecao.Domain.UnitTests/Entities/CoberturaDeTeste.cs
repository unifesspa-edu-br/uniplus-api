namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class CoberturaDeTeste
{
    internal static CoberturaDoCalendarioCongelada Para2026 =>
        CoberturaDoCalendarioCongelada.Criar(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)).Value!;
}
