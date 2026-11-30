namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Regras.ValueObjects;

internal static class PredicadoDnfMapping
{
    /// <summary>O predicado como OU de cláusulas, cada uma o E das suas condições.</summary>
    public static IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoDto>> ToDto(
        this PredicadoDnf predicado, QuantidadesDosDadosCitados quantidades)
    {
        ArgumentNullException.ThrowIfNull(predicado);
        ArgumentNullException.ThrowIfNull(quantidades);
        return [.. predicado.Clausulas.Select(c => (IReadOnlyList<CondicaoDoPredicadoDto>)
            [.. c.Condicoes.Select(d => new CondicaoDoPredicadoDto(d.Dado, quantidades.Operador(d.Dado, d.Operador), d.Valor))])];
    }
}
