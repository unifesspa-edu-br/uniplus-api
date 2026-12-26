namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using System.Text.RegularExpressions;
using System.Xml.Linq;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed partial class PaginaHtmlDoDocumentoTests
{
    private static readonly string[] ElementosComTextoDoDocumento = ["title", "h1", "h2", "caption", "th", "td"];

    private static readonly string[] ElementosPermitidos =
        ["html", "head", "title", "style", "body", "h1", "h2", "section", "table", "caption", "thead", "tbody", "tr", "th", "td", "p", "span"];

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<img src=http://exemplo.test/x.png>")]
    [InlineData("</title></caption></td><b>")]
    [InlineData("\" onclick=\"x\" 'y'")]
    [InlineData("Física & Química &lt;")]
    public void Montar_TextoComMarcacao_SaiComoTextoEmTodosOsLugares(string texto)
    {
        XElement pagina = Ler(PaginaHtmlDoDocumento.Montar(DocumentosDeTeste.ComOTextoEmTodosOsLugares(texto)));

        ElementosComTextoDoDocumento.Select(nome => pagina.Descendants(nome).Single().Value).Should().AllBe(texto);
        ElementosDe(pagina).Should().BeSubsetOf(ElementosPermitidos);
    }

    [Theory]
    [InlineData("Ana\u0000\u0007\u001B\u007F\u0085 Lima", "Ana  Lima")]
    [InlineData("\u202EAna\u202C \u2066Lima\u2069\u200E\u200F\u061C", "Ana Lima")]
    [InlineData("Ana\r\n\tLima", "Ana   Lima")]
    public void Montar_CaractereDeControleOuDeDirecao_NaoVaiParaAPagina(string texto, string esperado)
    {
        XElement pagina = Ler(PaginaHtmlDoDocumento.Montar(DocumentosDeTeste.ComOTextoEmTodosOsLugares(texto)));

        ElementosComTextoDoDocumento.Select(nome => pagina.Descendants(nome).Single().Value).Should().AllBe(esperado);
    }

    [Theory]
    [InlineData("João Conceição Ñandú")]
    [InlineData("Jose\u0301")]
    [InlineData("क्\u200Dष می\u200Cخواهم")]
    [InlineData("𠮷田")]
    public void Montar_AcentoOuJuncaoDeLetras_EhPreservado(string texto)
    {
        XElement pagina = Ler(PaginaHtmlDoDocumento.Montar(DocumentosDeTeste.ComOTextoEmTodosOsLugares(texto)));

        pagina.Descendants("td").Single().Value.Should().Be(texto);
    }

    [Fact]
    public void Montar_QualquerDocumento_NaoReferenciaEnderecoExterno()
    {
        XElement pagina = Ler(PaginaHtmlDoDocumento.Montar(DocumentosDeTeste.Resultado()));
        XElement rodape = Ler(PaginaHtmlDoDocumento.Rodape);

        foreach (XElement parte in new[] { pagina, rodape })
        {
            ElementosDe(parte).Should().BeSubsetOf(ElementosPermitidos);
            parte.DescendantsAndSelf().Attributes().Select(a => a.Name.LocalName).Should().BeSubsetOf(["lang", "scope", "class"]);
            parte.Descendants("style").Single().Value.Should().NotContainAny("url(", "@import", "http");
        }
    }

    [Fact]
    public void Montar_QualquerDocumento_ProibeBuscasAntesDoEstiloEDoTexto()
    {
        const string Politica =
            """<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">""";

        string pagina = PaginaHtmlDoDocumento.Montar(DocumentosDeTeste.Resultado());

        pagina.IndexOf(Politica, StringComparison.Ordinal).Should()
            .BePositive().And.BeLessThan(pagina.IndexOf("<style>", StringComparison.Ordinal));
    }

    [Fact]
    public void Montar_QualquerDocumento_DeclaraIdiomaETituloETitulosEmOrdem()
    {
        XElement pagina = Ler(PaginaHtmlDoDocumento.Montar(DocumentosDeTeste.Resultado()));

        pagina.Attribute("lang")!.Value.Should().Be("pt-BR");
        pagina.Descendants("title").Single().Value.Should().Be(DocumentosDeTeste.Titulo);
        pagina.Descendants().Where(e => e.Name.LocalName is "h1" or "h2").Select(e => (e.Name.LocalName, e.Value))
            .Should().Equal(("h1", DocumentosDeTeste.Titulo), ("h2", DocumentosDeTeste.Secao));
    }

    [Fact]
    public void Montar_Tabela_TemLegendaCabecalhoPorColunaELinhasNaOrdem()
    {
        XElement tabela = Ler(PaginaHtmlDoDocumento.Montar(DocumentosDeTeste.Resultado())).Descendants("table").Single();

        tabela.Elements().Select(e => e.Name.LocalName).Should().Equal("caption", "thead", "tbody");
        tabela.Element("caption")!.Value.Should().Be(DocumentosDeTeste.Legenda);
        tabela.Element("thead")!.Descendants("th").Select(th => (th.Attribute("scope")?.Value, th.Value))
            .Should().Equal(("col", "Posição"), ("col", "Nome"), ("col", "Motivo"));
        tabela.Element("tbody")!.Elements("tr").Select(tr => string.Join('|', tr.Elements("td").Select(td => td.Value)))
            .Should().Equal(
                $"1|{PersonasDeTeste.NomeSocialFernandaDrumond}|Não se aplica",
                $"2|{PersonasDeTeste.NomeKevinCarvalho}|{DocumentosDeTeste.Motivo}");
    }

    [Fact]
    public void Montar_Tabela_RepeteOCabecalhoEmCadaPagina() =>
        PaginaHtmlDoDocumento.Montar(DocumentosDeTeste.Resultado())
            .Should().Contain("thead { display: table-header-group; }");

    [Fact]
    public void Montar_VariasSecoesETabelas_MantemAOrdem()
    {
        TabelaDoDocumento Lista(string legenda) => new(legenda, ["Nome"], []);
        DocumentoComTabelas documento = new(
            "Listas", [new SecaoDoDocumento("B", [Lista("B1"), Lista("B2")]), new SecaoDoDocumento("A", [Lista("A1")])]);

        Ler(PaginaHtmlDoDocumento.Montar(documento)).Descendants("section")
            .Select(secao => string.Join('|', secao.Descendants().Where(e => e.Name.LocalName is "h2" or "caption").Select(e => e.Value)))
            .Should().Equal("B|B1|B2", "A|A1");
    }

    [Fact]
    public void Rodape_MostraAPaginaEOTotal()
    {
        XElement texto = Ler(PaginaHtmlDoDocumento.Rodape).Descendants("p").Single();

        texto.Value.Should().Be("Página  de ");
        texto.Elements("span").Select(span => span.Attribute("class")!.Value).Should().Equal("pageNumber", "totalPages");
    }

    private static IEnumerable<string> ElementosDe(XElement parte) => parte.DescendantsAndSelf().Select(e => e.Name.LocalName);

    // Sem os elementos meta e wbr, que não se fecham em HTML nem têm texto, a página é XML bem formado.
    private static XElement Ler(string pagina) =>
        XDocument.Parse(ElementoSemFechamento().Replace(pagina, string.Empty), LoadOptions.PreserveWhitespace).Root!;

    [GeneratedRegex("<meta [^>]*>|<wbr>")]
    private static partial Regex ElementoSemFechamento();
}
