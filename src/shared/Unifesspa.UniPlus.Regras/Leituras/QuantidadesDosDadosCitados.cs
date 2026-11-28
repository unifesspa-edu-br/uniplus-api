namespace Unifesspa.UniPlus.Regras.Leituras;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// A quantidade de valores de cada dado citado numa condição, de onde vem o sentido do rótulo do operador. Quem
/// monta diz de onde a quantidade veio: do catálogo, quando o processo ainda é rascunho, ou do conteúdo congelado,
/// quando ele foi publicado.
/// </summary>
public sealed class QuantidadesDosDadosCitados
{
    private readonly IReadOnlyDictionary<string, QuantidadeDeValores> _porDado;

    public QuantidadesDosDadosCitados(IReadOnlyDictionary<string, QuantidadeDeValores> porDado)
    {
        ArgumentNullException.ThrowIfNull(porDado);
        _porDado = porDado;
    }

    /// <summary>O operador da condição sobre o dado, com o rótulo no sentido da quantidade do dado.</summary>
    /// <exception cref="InvalidOperationException">O dado citado não tem quantidade: é defeito de quem montou, nunca um valor por omissão.</exception>
    public CodigoComRotulo<Operador> Operador(string dado, Operador operador) =>
        _porDado.TryGetValue(dado, out QuantidadeDeValores quantidade)
            ? OperadoresDoFato.ComRotulo(operador, quantidade)
            : throw new InvalidOperationException($"O dado '{dado}' citado na condição não tem quantidade de valores.");
}
