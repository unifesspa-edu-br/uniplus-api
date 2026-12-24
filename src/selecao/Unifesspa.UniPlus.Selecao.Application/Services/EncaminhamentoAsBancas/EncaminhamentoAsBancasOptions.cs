namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

/// <summary>O que cada instalação decide sobre a procura de quem enviou e ainda espera banca.</summary>
public sealed class EncaminhamentoAsBancasOptions
{
    public const string SectionName = "Selecao:EncaminhamentoAsBancas";
    public static readonly TimeSpan IntervaloMinimo = TimeSpan.FromSeconds(10);

    /// <summary>De quanto em quanto tempo o sistema procura quem enviou e ainda espera banca.</summary>
    public TimeSpan Intervalo { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Quantas convocações se conferem em cada transação.</summary>
    public int TamanhoDaPagina { get; set; } = 200;

    /// <summary>Se a procura tem intervalo e página aceitos.</summary>
    public bool Validas => Intervalo >= IntervaloMinimo && TamanhoDaPagina > 0;
}
