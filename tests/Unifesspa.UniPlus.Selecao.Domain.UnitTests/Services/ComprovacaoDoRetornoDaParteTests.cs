namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ComprovacaoDoRetornoDaParteTests
{
    [Theory]
    [InlineData(2, 3, true)]
    [InlineData(3, 3, true)]
    [InlineData(4, 3, false)]
    public void CabeNaParte_ComparaQuantidadeDePessoas(int arquivo, int parte, bool esperado) =>
        ComprovacaoDoRetornoDaParte.CabeNaParte(arquivo, parte).Should().Be(esperado);

    [Fact]
    public void QuantosNaoPertencemAParte_ArquivoVazio_Pertence() =>
        ComprovacaoDoRetornoDaParte.QuantosNaoPertencemAParte([], [Indice(1)]).Should().Be(0);

    [Fact]
    public void QuantosNaoPertencemAParte_TodosOsIndicesNaParte_Pertence() =>
        ComprovacaoDoRetornoDaParte.QuantosNaoPertencemAParte([Indice(1)], [Indice(1), Indice(2)]).Should().Be(0);

    [Fact]
    public void QuantosNaoPertencemAParte_IndiceForaDaParte_NaoPertence() =>
        ComprovacaoDoRetornoDaParte.QuantosNaoPertencemAParte([Indice(1), Indice(2)], [Indice(1)]).Should().Be(1);

    [Fact]
    public void QuantosNaoPertencemAParte_ParteVaziaEArquivoNaoVazio_NaoPertence() =>
        ComprovacaoDoRetornoDaParte.QuantosNaoPertencemAParte([Indice(1)], []).Should().Be(1);

    [Fact]
    public void QuantosNaoPertencemAParte_TodosForaDaParte_ContaTodos() =>
        ComprovacaoDoRetornoDaParte.QuantosNaoPertencemAParte([Indice(1), Indice(2)], [Indice(3)]).Should().Be(2);

    private static IndiceCegoDoCpf Indice(byte valor) => IndiceCegoDoCpf.De([valor]);
}
