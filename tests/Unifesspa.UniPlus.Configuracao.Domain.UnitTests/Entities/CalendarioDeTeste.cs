namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;

internal static class CalendarioDeTeste
{
    internal static Result<CalendarioDiasUteis> Criar(string? versao, IReadOnlyList<DiaNaoUtilCriacao?>? dias) =>
        CalendarioDiasUteis.Criar(versao, new DateOnly(2026, 1, 1), new DateOnly(2028, 12, 31), dias);
}
