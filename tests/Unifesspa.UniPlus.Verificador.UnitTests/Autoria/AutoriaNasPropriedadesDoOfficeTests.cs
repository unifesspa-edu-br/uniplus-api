namespace Unifesspa.UniPlus.Verificador.UnitTests.Autoria;

using AwesomeAssertions;

using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Autoria;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

public sealed class AutoriaNasPropriedadesDoOfficeTests
{
    private const string Fernanda = PersonasDeTeste.NomeFernandaDrumond;
    private const string Kevin = PersonasDeTeste.NomeKevinCarvalho;
    private const string Empresa = "Empresa Fictícia de Teste";
    private const string PropriedadesBasicas = "http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties";
    private const string Miniatura = "http://schemas.openxmlformats.org/package/2006/relationships/metadata/thumbnail";
    private const string TipoXml = "application/xml";
    private const string DadosDaParte = "<ds:datastoreItem xmlns:ds=\"http://schemas.openxmlformats.org/officeDocument/2006/customXml\"/>";

    private static readonly AutoriaNoOffice Office = new();

    [Fact(DisplayName = "Nas propriedades básicas fica só título, assunto, idioma, datas e revisão")]
    public void PropriedadesBasicas_FicaAListaPermitida()
    {
        string core = $"""
            <cp:coreProperties xmlns:cp="http://schemas.openxmlformats.org/package/2006/metadata/core-properties" xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:dcterms="http://purl.org/dc/terms/" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"><dc:title>Declaração de renda</dc:title><dc:subject>PSR</dc:subject><dc:creator>{Fernanda}</dc:creator><cp:keywords>{Kevin}</cp:keywords><dc:description>{Kevin}</dc:description><cp:lastModifiedBy>{Kevin}</cp:lastModifiedBy><cp:revision>4</cp:revision><cp:lastPrinted>2026-12-01T10:00:00Z</cp:lastPrinted><dcterms:created xsi:type="dcterms:W3CDTF">2026-12-01T10:00:00Z</dcterms:created><dcterms:modified xsi:type="dcterms:W3CDTF">2026-12-02T10:00:00Z</dcterms:modified><cp:category>{Kevin}</cp:category><dc:language>pt-BR</dc:language></cp:coreProperties>
            """;

        PacoteLido depois = PacoteLido.SemAutoria(
            Office, DocumentoDoOfficeBuilder.Docx().Com("docProps/core.xml", core, TipoXml, PropriedadesBasicas, string.Empty).Montar());

        depois.NaoDeveTer(Fernanda, Kevin);
        depois.Xml("docProps/core.xml").Root!.Elements().Select(static elemento => elemento.Name.LocalName)
            .Should().Equal("title", "subject", "revision", "lastPrinted", "created", "modified", "language");
        depois.Texto("docProps/core.xml").Should().Contain("Declaração de renda").And.Contain("xsi:type=\"dcterms:W3CDTF\"");
    }

    [Theory(DisplayName = "Nas propriedades estendidas saem empresa, gerente e modelo, no formato usual e no estrito")]
    [InlineData("http://schemas.openxmlformats.org/officeDocument/2006/extended-properties")]
    [InlineData("http://purl.oclc.org/ooxml/officeDocument/extendedProperties")]
    public void PropriedadesEstendidas_SaemEmpresaEGerente(string espaco)
    {
        string app = $"""<p:Properties xmlns:p="{espaco}"><p:Template>{Kevin}.dotm</p:Template><p:Pages>2</p:Pages><p:Company>{Empresa}</p:Company><p:Manager>{Fernanda}</p:Manager><p:HyperlinkBase>C:\Users\{Kevin}</p:HyperlinkBase><p:AppVersion>16.0000</p:AppVersion></p:Properties>""";

        PacoteLido depois = PacoteLido.SemAutoria(
            Office, DocumentoDoOfficeBuilder.Xlsx().Com("docProps/app.xml", app, TipoXml, $"{DocumentoDoOfficeBuilder.Relacoes}/extended-properties", string.Empty).Montar());

        depois.NaoDeveTer(Fernanda, Kevin, Empresa);
        depois.Xml("docProps/app.xml").Root!.Elements().Select(static elemento => elemento.Name.LocalName).Should().Equal("Pages", "AppVersion");
    }

    [Theory(DisplayName = "As propriedades personalizadas saem com a relação e o tipo declarado, seja qual for a caixa do nome")]
    [InlineData("docProps/custom.xml", "http://schemas.openxmlformats.org/officeDocument/2006/custom-properties")]
    [InlineData("DOCPROPS/Custom.XML", "http://purl.oclc.org/ooxml/officeDocument/customProperties")]
    public void PropriedadesPersonalizadas_SaemInteiras(string parte, string espaco)
    {
        string custom = $"""<Properties xmlns="{espaco}"><property name="Revisor"><v>{Fernanda}</v></property></Properties>""";

        PacoteLido depois = PacoteLido.SemAutoria(
            Office, DocumentoDoOfficeBuilder.Docx().Com(parte, custom, TipoXml, $"{DocumentoDoOfficeBuilder.Relacoes}/custom-properties", string.Empty).Montar());

        DeveTerSaido(depois, parte, "_rels/.rels");
        depois.NaoDeveTer(Fernanda);
    }

    [Fact(DisplayName = "A parte que sai é achada pela relação mesmo escrita com outra caixa e caminho relativo")]
    public void RelacaoComOutraCaixa_SaiComAParte()
    {
        string custom = $"""<Properties xmlns="http://schemas.openxmlformats.org/officeDocument/2006/custom-properties"><property name="a"><v>{Fernanda}</v></property></Properties>""";
        byte[] original = DocumentoDoOfficeBuilder.Docx().Com("docProps/custom.xml", custom, TipoXml)
            .ComRelacao($"{DocumentoDoOfficeBuilder.Relacoes}/custom-properties", "../DocProps/CUSTOM.xml").Montar();

        DeveTerSaido(PacoteLido.SemAutoria(Office, original), "custom", "word/_rels/document.xml.rels");
    }

    [Fact(DisplayName = "A miniatura da primeira página sai com a relação")]
    public void Miniatura_SaiComARelacao()
    {
        byte[] original = DocumentoDoOfficeBuilder.Docx().Com("docProps/thumbnail.jpeg", "imagem", "image/jpeg", Miniatura, string.Empty).Montar();

        DeveTerSaido(PacoteLido.SemAutoria(Office, original), "thumbnail", "_rels/.rels");
    }

    [Fact(DisplayName = "As propriedades do SharePoint saem com as partes que só elas usavam, e os outros dados em XML ficam")]
    public void PropriedadesDoSharePoint_SaemComAsDependentes()
    {
        string sharePoint = $"""<p:properties xmlns:p="http://schemas.microsoft.com/office/2006/metadata/properties"><DisplayName>{Kevin}</DisplayName></p:properties>""";
        const string Bibliografia = "<b:Sources xmlns:b=\"http://schemas.openxmlformats.org/officeDocument/2006/bibliography\"/>";
        byte[] original = DocumentoDoOfficeBuilder.Docx()
            .Com("customXml/item1.xml", sharePoint, relacao: $"{DocumentoDoOfficeBuilder.Relacoes}/customXml")
            .Com("customXml/itemProps1.xml", DadosDaParte, TipoXml, $"{DocumentoDoOfficeBuilder.Relacoes}/customXmlProps", "customXml/item1.xml")
            .Com("customXml/item2.xml", Bibliografia, relacao: $"{DocumentoDoOfficeBuilder.Relacoes}/customXml")
            .Com("customXml/itemProps2.xml", DadosDaParte, TipoXml, $"{DocumentoDoOfficeBuilder.Relacoes}/customXmlProps", "customXml/item2.xml")
            .Montar();

        PacoteLido depois = PacoteLido.SemAutoria(Office, original);

        depois.NaoDeveTer(Kevin, "item1", "itemProps1");
        depois.Nomes.Should().Contain(["customXml/item2.xml", "customXml/itemProps2.xml", "customXml/_rels/item2.xml.rels"]);
        depois.Texto("word/_rels/document.xml.rels").Should().Contain("item2.xml");
    }

    private static void DeveTerSaido(PacoteLido depois, string parte, string relacoes)
    {
        depois.Nomes.Should().NotContain(nome => nome.Contains(parte, StringComparison.OrdinalIgnoreCase));
        depois.Texto("[Content_Types].xml").Should().NotContainEquivalentOf(parte);
        depois.Texto(relacoes).Should().NotContainEquivalentOf(parte);
        depois.Nomes.Should().Contain("word/document.xml");
    }
}
