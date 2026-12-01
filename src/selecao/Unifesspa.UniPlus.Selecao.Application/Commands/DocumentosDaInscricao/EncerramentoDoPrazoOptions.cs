namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

public sealed class EncerramentoDoPrazoOptions
{
    public const string SectionName = "Selecao:EncerramentoDoPrazo";
    public static readonly TimeSpan IntervaloMinimo = TimeSpan.FromSeconds(10);
    public TimeSpan Intervalo { get; set; } = TimeSpan.FromMinutes(1);
    public int TamanhoDoLote { get; set; } = 100;
}
