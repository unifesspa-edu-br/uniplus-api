namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using System.Globalization;

internal static class FormatacaoDeInstante
{
    internal static string Formatar(DateTimeOffset instante, TimeZoneInfo fuso) =>
        TimeZoneInfo.ConvertTime(instante, fuso).ToString("dd/MM/yyyy 'às' HH'h'mm", CultureInfo.InvariantCulture);
}
