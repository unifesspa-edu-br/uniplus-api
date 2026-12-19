namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class CorteDaNota
{
    // A divisão ocorre uma só vez; o fator deve multiplicar a soma ponderada antes dela.
    public static decimal NaPrecisao(MediaPonderada media, RegraDeArredondamentoDaNota regra, int casas)
    {
        ArgumentNullException.ThrowIfNull(media);
        ArgumentOutOfRangeException.ThrowIfNegative(casas);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(casas, NotaFinal.Escala);
        MidpointRounding corte = regra switch
        {
            RegraDeArredondamentoDaNota.Truncar => MidpointRounding.ToZero,
            RegraDeArredondamentoDaNota.ArredondarAPartirDeCinco => MidpointRounding.AwayFromZero,
            _ => throw new ArgumentOutOfRangeException(nameof(regra)),
        };
        return decimal.Round(media.Valor, casas, corte);
    }
}
