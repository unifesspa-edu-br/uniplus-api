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
    public void PertenceTodoOArquivoAParte_ArquivoVazio_Pertence() =>
        ComprovacaoDoRetornoDaParte.PertenceTodoOArquivoAParte([], [Indice(1)]).Should().BeTrue();

    [Fact]
    public void PertenceTodoOArquivoAParte_TodosOsIndicesNaParte_Pertence() =>
        ComprovacaoDoRetornoDaParte.PertenceTodoOArquivoAParte([Indice(1)], [Indice(1), Indice(2)]).Should().BeTrue();

    [Fact]
    public void PertenceTodoOArquivoAParte_IndiceForaDaParte_NaoPertence() =>
        ComprovacaoDoRetornoDaParte.PertenceTodoOArquivoAParte([Indice(1), Indice(2)], [Indice(1)]).Should().BeFalse();

    [Fact]
    public void PertenceTodoOArquivoAParte_ParteVaziaEArquivoNaoVazio_NaoPertence() =>
        ComprovacaoDoRetornoDaParte.PertenceTodoOArquivoAParte([Indice(1)], []).Should().BeFalse();

    private static IndiceCegoDoCpf Indice(byte valor) => IndiceCegoDoCpf.De([valor]);
}
