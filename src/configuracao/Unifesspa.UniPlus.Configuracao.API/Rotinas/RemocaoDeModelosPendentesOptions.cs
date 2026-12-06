namespace Unifesspa.UniPlus.Configuracao.API.Rotinas;

internal sealed class RemocaoDeModelosPendentesOptions
{
    public const string SectionName = "Configuracao:RemocaoDeModelosPendentes";
    public static readonly TimeSpan IntervaloMinimo = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan IntervaloMaximo = TimeSpan.FromDays(1);
    public TimeSpan Intervalo { get; set; } = TimeSpan.FromHours(1);
}
