namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Enums;

using Unifesspa.UniPlus.Kernel.Extensions;

/// <summary>
/// Um intervalo de tempo com extremos opcionais, sempre em UTC. O offset com que o instante chegou é forma
/// de transporte, e não dado de domínio; a comparação é por instante.
/// </summary>
public sealed record JanelaDeTempo
{
    public JanelaDeTempo(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        Inicio = EmUtc(inicio);
        Fim = EmUtc(fim);
    }

    public DateTimeOffset? Inicio { get; }

    public DateTimeOffset? Fim { get; }

    public bool Completa => Inicio.HasValue && Fim.HasValue;

    public bool Invertida => Completa && Fim < Inicio;

    /// <summary>O primeiro extremo que falta (<c>inicio</c> ou <c>fim</c>), ou nulo quando a janela é completa.</summary>
    public string? ExtremoAusente => ExtremoQueFalta();

    /// <summary>Converte para UTC e descarta a fração de microssegundo que o banco não guarda.</summary>
    public static DateTimeOffset? EmUtc(DateTimeOffset? instante) =>
        instante?.ToUniversalTime().TruncadoEmMicrossegundos();

    /// <summary>
    /// Se este período, de uma fase que vem antes, coincide em parte com o da fase que vem depois: o término dela é posterior ao
    /// início da outra. O término que só encosta no início da outra não coincide, e o período invertido não tem extremos
    /// confiáveis, de modo que não se avalia.
    /// </summary>
    public bool CoincideEmParteComAPosterior(JanelaDeTempo posterior)
    {
        ArgumentNullException.ThrowIfNull(posterior);

        return !Invertida && !posterior.Invertida && Fim > posterior.Inicio;
    }

    public PosicaoNaJanela PosicaoDe(DateTimeOffset instante)
    {
        if (Inicio is { } inicio && instante < inicio)
        {
            return PosicaoNaJanela.Antes;
        }

        return Fim is { } fim && instante > fim ? PosicaoNaJanela.Depois : PosicaoNaJanela.Dentro;
    }

    private string? ExtremoQueFalta()
    {
        if (Inicio is null)
        {
            return "inicio";
        }

        return Fim is null ? "fim" : null;
    }
}
