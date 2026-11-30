namespace Unifesspa.UniPlus.Regras.UnitTests.Enums;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;

public sealed class OperadoresDoDadoTests
{
    private static string[] RotulosDe(TipoDominioDado dominio, QuantidadeDeValores quantidade) =>
        [.. OperadoresDoDado.Admitidos(dominio).Select(operador => OperadoresDoDado.Rotulo(operador, quantidade))];

    [Fact(DisplayName = "Os operadores admitidos por domínio seguem a matriz da ADR-0111")]
    public void Admitidos_DeCadaDominio_SeguemAMatriz()
    {
        Operador[] booleano = [Operador.Igual, Operador.Diferente];
        Operador[] numerico = [Operador.Igual, Operador.Diferente, Operador.MaiorIgual, Operador.MenorIgual];
        Operador[] categorico = [Operador.Igual, Operador.Diferente, Operador.AlgumDe, Operador.NenhumDe];

        OperadoresDoDado.Admitidos(TipoDominioDado.Booleano).Should().Equal(booleano);
        OperadoresDoDado.Admitidos(TipoDominioDado.Numerico).Should().Equal(numerico);
        OperadoresDoDado.Admitidos(TipoDominioDado.CategoricoEstatico).Should().Equal(categorico);
        OperadoresDoDado.Admitidos(TipoDominioDado.CategoricoDinamico).Should().Equal(categorico);
    }

    [Fact(DisplayName = "Categórico de valor único lê os operadores sobre um valor")]
    public void Rotulo_CategoricoDeValorUnico_LeSobreUmValor() =>
        RotulosDe(TipoDominioDado.CategoricoEstatico, QuantidadeDeValores.ValorUnico)
            .Should().Equal("é igual a", "é diferente de", "é um de", "não é nenhum de");

    [Fact(DisplayName = "Categórico de vários valores lê os operadores sobre o conjunto")]
    public void Rotulo_CategoricoMultivalorado_LeSobreOConjunto() =>
        RotulosDe(TipoDominioDado.CategoricoDinamico, QuantidadeDeValores.VariosValores)
            .Should().Equal("inclui", "não inclui", "inclui algum de", "não inclui nenhum de");

    [Fact(DisplayName = "Numérico admite igualdade, diferença e os limites, lidos sobre um valor")]
    public void Rotulo_Numerico_LeSobreUmValor() =>
        RotulosDe(TipoDominioDado.Numerico, QuantidadeDeValores.ValorUnico)
            .Should().Equal("é igual a", "é diferente de", "maior ou igual a", "menor ou igual a");

    [Fact(DisplayName = "Booleano admite só igualdade e diferença, lidas sobre um valor")]
    public void Rotulo_Booleano_LeSobreUmValor() =>
        RotulosDe(TipoDominioDado.Booleano, QuantidadeDeValores.ValorUnico).Should().Equal("é igual a", "é diferente de");

    [Theory(DisplayName = "Operador que só vale sobre um valor não tem rótulo de conjunto")]
    [InlineData(Operador.MaiorIgual)]
    [InlineData(Operador.MenorIgual)]
    public void Rotulo_OperadorNumericoSobreConjunto_Recusa(Operador operador) =>
        FluentActions.Invoking(() => OperadoresDoDado.Rotulo(operador, QuantidadeDeValores.VariosValores))
            .Should().Throw<InvalidOperationException>();
}
