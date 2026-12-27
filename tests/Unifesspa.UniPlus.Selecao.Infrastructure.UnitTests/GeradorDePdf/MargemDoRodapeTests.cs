namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;

public sealed class MargemDoRodapeTests
{
    [Theory(DisplayName = "A margem cresce com as linhas que os nomes ocupam, e a página deitada precisa de menos linhas")]
    [InlineData(1, OrientacaoDaPagina.EmPe, "2.86cm")]
    [InlineData(4, OrientacaoDaPagina.EmPe, "3.29cm")]
    [InlineData(4, OrientacaoDaPagina.Deitada, "2.86cm")]
    [InlineData(20, OrientacaoDaPagina.EmPe, "5.44cm")]
    public void Da_QuantidadeDeNomes_AumentaAMargem(int nomes, OrientacaoDaPagina orientacao, string esperada) =>
        Margem([.. Enumerable.Repeat("Betina Fictícia Santos", nomes)], orientacao).Should().Be(esperada);

    [Theory(DisplayName = "A palavra maior que uma linha ocupa as linhas de que precisa")]
    [InlineData(73, "3.29cm")]
    [InlineData(74, "3.29cm")]
    [InlineData(75, "3.72cm")]
    [InlineData(200, "4.15cm")]
    public void Da_NomeSemEspacos_ContaAsLinhasDaPalavra(int letras, string esperada) =>
        Margem([new string('M', letras)], OrientacaoDaPagina.EmPe).Should().Be(esperada);

    private static string Margem(string[] nomes, OrientacaoDaPagina orientacao) =>
        MargemDoRodape.Da(DocumentosDeTeste.ComAssinantes(new(DocumentosDeTeste.LocalEData, nomes), orientacao));
}
