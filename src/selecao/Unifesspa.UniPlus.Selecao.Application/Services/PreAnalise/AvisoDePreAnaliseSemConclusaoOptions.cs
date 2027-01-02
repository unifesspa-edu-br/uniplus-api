namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

/// <summary>De quanto em quanto tempo as pré-análises sem conclusão são conferidas e com quanta antecedência o aviso sai.</summary>
public sealed class AvisoDePreAnaliseSemConclusaoOptions
{
    public const string SectionName = "Selecao:AvisoDePreAnaliseSemConclusao";

    public static readonly TimeSpan IntervaloMinimo = TimeSpan.FromMinutes(1);

    public TimeSpan Intervalo { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>Quanto antes do fim do prazo sai o primeiro aviso.</summary>
    public TimeSpan PrimeiraAntecedencia { get; set; } = TimeSpan.FromHours(48);

    /// <summary>Quanto antes do fim do prazo sai o segundo aviso.</summary>
    public TimeSpan SegundaAntecedencia { get; set; } = TimeSpan.FromHours(24);
}
