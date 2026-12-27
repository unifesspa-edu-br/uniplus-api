namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Onde o texto do documento pode mudar de linha e de página.</summary>
public sealed class QuebraDeLinhaNaPaginaHtmlTests
{
    private const string Ponto = "<wbr>";

    [Fact(DisplayName = "A célula só corta a palavra que não cabe sozinha na linha: o estilo que corta qualquer palavra não volta")]
    public void Estilo_NaoCortaPalavraQueCabe() =>
        Pagina("Texto").Should().Contain("overflow-wrap: break-word;").And.NotContain("anywhere");

    [Theory(DisplayName = "O título da seção e a legenda não se dividem entre duas páginas nem ficam longe da tabela")]
    [InlineData("h2 {")]
    [InlineData("caption {")]
    public void Estilo_TituloELegenda_NaoSeDividem(string regra) =>
        Pagina("Texto").Split('\n').Should().ContainSingle(linha => linha.StartsWith(regra, StringComparison.Ordinal))
            .Which.Should().Contain("break-inside: avoid;").And.Contain("break-after: avoid;");

    [Theory(DisplayName = "Só a palavra com mais de 20 letras ganha pontos de quebra, um a cada 20")]
    [InlineData(20, "20")]
    [InlineData(21, "20 1")]
    [InlineData(40, "20 20")]
    [InlineData(41, "20 20 1")]
    public void Celula_PalavraLonga_GanhaPontos(int letras, string partes) =>
        string.Join(' ', Celula(new string('a', letras)).Split(Ponto).Select(static parte => parte.Length)).Should().Be(partes);

    [Theory(DisplayName = "O texto longo de palavras comuns não ganha ponto de quebra")]
    [InlineData(PersonasDeTeste.NomeSocialFernandaDrumond)]
    [InlineData("Candidatos que tenham cursado integralmente o ensino médio em escolas públicas")]
    public void Celula_PalavrasComuns_SemPonto(string texto) => Celula(texto).Should().Be(texto);

    [Fact(DisplayName = "Na frase, só a palavra longa ganha pontos, e os espaços continuam os mesmos")]
    public void Celula_FraseComPalavraLonga_SoElaGanhaPontos() =>
        Celula($"Item  {new string('a', 21)} fim").Should().Be($"Item  {new string('a', 20)}{Ponto}a fim");

    [Theory(DisplayName = "O ponto fica entre letras inteiras, sem separar o acento combinado, o par substituto nem o caractere especial")]
    [InlineData("e\u0301")]
    [InlineData("𠮷", "&#x20BB7;")]
    [InlineData("&", "&amp;")]
    [InlineData("<", "&lt;")]
    public void Celula_LetraDeVariosCaracteres_NaoSeDivide(string letra, string? naPagina = null)
    {
        string escrita = naPagina ?? letra;

        Celula(Repetida(letra, 21)).Should().Be($"{Repetida(escrita, 20)}{Ponto}{escrita}");
    }

    [Theory(DisplayName = "O texto que se lê é o original, sem espaço nem hífen a mais")]
    [InlineData("Nomeinventadosemespacosnemhifensparaotestedaquebra")]
    [InlineData("Josée\u0301-Conceição-Ñandú-com-muitos-hifens-e-&-sem-espaço 𠮷田𠮷田𠮷田𠮷田𠮷田𠮷田𠮷田𠮷田𠮷田𠮷田𠮷田")]
    public void Celula_SemOsPontos_EhOTextoOriginal(string texto)
    {
        string celula = Celula(texto);

        celula.Should().Contain(Ponto);
        WebUtility.HtmlDecode(celula.Replace(Ponto, string.Empty, StringComparison.Ordinal)).Should().Be(texto);
    }

    [Fact(DisplayName = "O título do documento não ganha ponto de quebra, que apareceria como texto")]
    public void Titulo_PalavraLonga_SemPonto()
    {
        string palavra = new('a', 50);

        Pagina(palavra).Should().Contain($"<title>{palavra}</title>");
    }

    private static string Pagina(string texto) => PaginaHtmlDoDocumento.Montar(DocumentosDeTeste.ComOTextoEmTodosOsLugares(texto));

    private static string Repetida(string letra, int vezes) => string.Concat(Enumerable.Repeat(letra, vezes));

    private static string Celula(string texto)
    {
        string depois = Pagina(texto).Split("<td>")[1];
        return depois[..depois.IndexOf("</td>", StringComparison.Ordinal)];
    }
}
