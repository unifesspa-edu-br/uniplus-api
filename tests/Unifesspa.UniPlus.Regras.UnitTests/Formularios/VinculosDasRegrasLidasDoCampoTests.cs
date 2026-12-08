namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class VinculosDasRegrasLidasDoCampoTests
{
    [Fact]
    public void Vinculos_RestricaoEValorDoCampo_ReuneDadosEValores()
    {
        RegrasLidasDoCampo regras = new(null, Obrigatoriedade.Nunca,
            [new MunicipiosDaUf("UF"), new OpcoesPermitidas([new OpcoesCondicionadas(null, ["PRIMEIRA", "SEGUNDA"])])], null);

        VinculosDeDados vinculos = regras.Vinculos("CAMPO");

        vinculos.Dados.Order(StringComparer.Ordinal).Should().Equal("CAMPO", "UF");
        vinculos.Valores.OrderBy(static v => v.Valor, StringComparer.Ordinal).Should().Equal(("CAMPO", "PRIMEIRA"), ("CAMPO", "SEGUNDA"));
    }

    [Fact]
    public void Vinculos_DadoNuloENenhumaRegra_NaoLanca()
    {
        VinculosDeDados vinculos = new RegrasLidasDoCampo(null, null, [null], null).Vinculos(null);

        vinculos.Dados.Should().BeEmpty();
        vinculos.Valores.Should().BeEmpty();
    }
}
