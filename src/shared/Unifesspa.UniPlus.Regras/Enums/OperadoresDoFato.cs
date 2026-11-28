namespace Unifesspa.UniPlus.Regras.Enums;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// A matriz operador × domínio da ADR-0111 e o rótulo de cada operador conforme a quantidade de valores do dado: quais
/// operadores uma condição aceita sobre um dado e como a pessoa os lê. <see cref="Operador.Diferente"/> acompanha
/// <see cref="Operador.Igual"/> em todo domínio onde ele vale, e <see cref="Operador.NenhumDe"/> acompanha
/// <see cref="Operador.AlgumDe"/>, que só vale nos dois domínios categóricos. Só o dado de opção tem mais de um valor, e o catálogo recusa o contrário.
/// </summary>
public static class OperadoresDoFato
{
    private static readonly Operador[] Booleano = [Operador.Igual, Operador.Diferente];

    private static readonly Operador[] Numerico = [Operador.Igual, Operador.Diferente, Operador.MaiorIgual, Operador.MenorIgual];

    private static readonly Operador[] Categorico = [Operador.Igual, Operador.Diferente, Operador.AlgumDe, Operador.NenhumDe];

    /// <summary>
    /// Os operadores que o domínio admite, na ordem em que a tela os oferece (o primeiro é o padrão da condição nova).
    /// Nenhum quando o dado não é citável em regra (texto, data, endereço).
    /// </summary>
    public static IReadOnlyList<Operador> Admitidos(TipoDominioFato dominio) => dominio switch
    {
        TipoDominioFato.Booleano => Booleano,
        TipoDominioFato.Numerico => Numerico,
        TipoDominioFato.CategoricoEstatico or TipoDominioFato.CategoricoDinamico => Categorico,
        _ => [],
    };

    /// <summary>Se o domínio admite o operador.</summary>
    public static bool Admite(TipoDominioFato dominio, Operador operador) => Admitidos(dominio).Contains(operador);

    /// <summary>O rótulo do operador no sentido que a quantidade de valores do dado dá a ele.</summary>
    /// <exception cref="InvalidOperationException">O operador não vale sobre conjunto e não declara rótulo para ele.</exception>
    public static string Rotulo(Operador operador, QuantidadeDeValores quantidade) =>
        quantidade == QuantidadeDeValores.VariosValores
            ? RotulosSobreConjunto.De(operador) ?? throw new InvalidOperationException($"O operador {operador} não vale sobre conjunto.")
            : operador.Rotulo();

    /// <summary>O operador na forma de resposta: o código e o rótulo no sentido que a quantidade de valores do dado dá a ele.</summary>
    /// <exception cref="InvalidOperationException">O operador não vale sobre conjunto e não declara rótulo para ele.</exception>
    public static CodigoComRotulo<Operador> ComRotulo(Operador operador, QuantidadeDeValores quantidade) =>
        CodigoComRotulo<Operador>.De(operador, Rotulo(operador, quantidade));
}
