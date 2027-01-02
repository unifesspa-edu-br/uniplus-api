namespace Unifesspa.UniPlus.Verificador.UnitTests.Autoria;

using AwesomeAssertions;

using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Autoria;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Verificador.UnitTests.Cenarios.DocumentoOpenDocumentBuilder;

public sealed class AutoriaNoOpenDocumentTests
{
    private const string Fernanda = PersonasDeTeste.NomeFernandaDrumond;
    private const string Kevin = PersonasDeTeste.NomeKevinCarvalho;

    private static readonly AutoriaNoOpenDocument OpenDocument = new();

    [Theory(DisplayName = "Nos metadados, inclusive os de objeto dentro do documento, fica só a lista permitida")]
    [InlineData("meta.xml")]
    [InlineData("Object 1/meta.xml")]
    public void Metadados_FicaAListaPermitida(string parte)
    {
        string metadados = Metadados(
            $"""<meta:generator>LibreOffice</meta:generator><meta:initial-creator>{Fernanda}</meta:initial-creator><dc:creator>{Kevin}</dc:creator><meta:printed-by>{Kevin}</meta:printed-by><dc:title>Declaração</dc:title><dc:date>2026-12-01T10:00:00</dc:date><meta:user-defined meta:name="Revisor">{Kevin}</meta:user-defined><meta:template xlink:href="file:///home/{Kevin}/modelo.ott"/><meta:document-statistic meta:page-count="2"/>""");

        PacoteLido depois = PacoteLido.SemAutoria(OpenDocument, Odt().Com(parte, metadados).Montar());

        depois.NaoDeveTer(Fernanda, Kevin);
        depois.Xml(parte).Root!.Elements().Single().Elements().Select(static elemento => elemento.Name.LocalName)
            .Should().Equal("generator", "title", "date", "document-statistic");
    }

    [Theory(DisplayName = "Na anotação e na alteração registrada o nome vira Autor, as iniciais saem e o texto fica")]
    [InlineData("meta:creator-initials")]
    [InlineData("loext:sender-initials")]
    [InlineData("text:sender-initials")]
    public void AnotacaoEAlteracao_PerdemSoONome(string iniciais)
    {
        string corpo = $"""<text:tracked-changes><text:changed-region><text:deletion><office:change-info><dc:creator>{Kevin}</dc:creator><dc:date>2026-12-01T10:00:00</dc:date></office:change-info><text:p>excluído</text:p></text:deletion></text:changed-region></text:tracked-changes><text:p><office:annotation><dc:creator>{Fernanda}</dc:creator><{iniciais}>FLND</{iniciais}><text:p>Conferir</text:p></office:annotation>Texto</text:p>""";

        PacoteLido depois = PacoteLido.SemAutoria(OpenDocument, Odt(corpo).Montar());

        depois.NaoDeveTer(Fernanda, Kevin, "FLND", "initials");
        depois.Texto("content.xml").Should().Contain("<dc:creator>Autor</dc:creator><text:p>Conferir").And.Contain("excluído").And.Contain("2026-12-01T10:00:00");
    }

    [Fact(DisplayName = "O nome é achado pelo espaço de nomes, com qualquer prefixo, também na planilha")]
    public void OutroPrefixo_TambemPerdeONome()
    {
        string corpo = $"""<o:annotation xmlns:o="urn:oasis:names:tc:opendocument:xmlns:office:1.0" xmlns:q="http://purl.org/dc/elements/1.1/"><q:creator>{Kevin}</q:creator></o:annotation>""";

        PacoteLido depois = PacoteLido.SemAutoria(OpenDocument, Ods(corpo).Montar());

        depois.NaoDeveTer(Kevin);
        depois.Texto("content.xml").Should().Contain("<q:creator>Autor</q:creator>");
    }

    [Theory(DisplayName = "O campo com os dados de quem usa o programa fica, sem o texto gravado")]
    [InlineData("text:sender-lastname", "")]
    [InlineData("text:sender-initials", " text:fixed=\"false\"")]
    public void CampoDeRemetente_PerdeSoOTexto(string campo, string atributo)
    {
        byte[] original = Odt($"<text:p>De: <{campo}{atributo}>{Kevin}</{campo}>, em Marabá</text:p>").Montar();

        PacoteLido depois = PacoteLido.SemAutoria(OpenDocument, original);

        depois.NaoDeveTer(Kevin);
        depois.Texto("content.xml").Should().Contain($"De: <{campo}{atributo}></{campo}>, em Marabá");
    }

    [Fact(DisplayName = "As miniaturas saem com a linha do manifesto")]
    public void Miniaturas_SaemComALinhaDoManifesto()
    {
        PacoteLido depois = PacoteLido.SemAutoria(OpenDocument, Odt().Com("Thumbnails/thumbnail.png", "imagem").Montar());

        depois.NaoDeveTer("Thumbnails");
        depois.Texto("META-INF/manifest.xml").Should().Contain("content.xml");
    }

    [Theory(DisplayName = "Os campos comuns e as ligações com a internet são aceitos e continuam iguais")]
    [InlineData("<text:p><text:page-number>1</text:page-number> de <text:page-count>2</text:page-count></text:p>")]
    [InlineData("<text:p><text:title>Declaração</text:title><text:modification-date/></text:p>")]
    [InlineData("<text:p><text:file-name text:display=\"name\">a</text:file-name><text:sender-fax/></text:p>")]
    [InlineData("<text:p><text:file-name text:display=\"name-and-extension\">a.odt</text:file-name></text:p>")]
    [InlineData("<text:a xlink:href=\"https://www.unifesspa.edu.br/\">site</text:a>")]
    [InlineData("<text:a xlink:href=\"mailto:ceps@exemplo.test\">e-mail</text:a>")]
    [InlineData("<draw:frame><draw:image xlink:href=\"Pictures/brasao.png\"/></draw:frame>")]
    [InlineData("<draw:frame><draw:object xlink:href=\"./Object 1\"/></draw:frame>")]
    [InlineData("<draw:frame><draw:image xlink:href=\"./ObjectReplacements/Object 1\"/></draw:frame>")]
    [InlineData("<text:a xlink:href=\"portal.exemplo.br\">site</text:a>")]
    public void ConteudoComum_EAceito(string corpo)
    {
        byte[] original = Odt(corpo).Com("Configurations2/accelerator/current.xml", string.Empty).Com("Configurations2/images/", string.Empty).Montar();

        PacoteLido.SemAutoria(OpenDocument, original).Bytes("content.xml").Should().Equal(PacoteLido.De(original).Bytes("content.xml"));
    }

    [Theory(DisplayName = "O conteúdo que impede a retirada recusa o documento, com a causa")]
    [InlineData("<text:author-name text:fixed=\"false\">a</text:author-name>", CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria)]
    [InlineData("<text:initial-creator/>", CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria)]
    [InlineData("<text:user-defined text:name=\"Revisor\"/>", CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria)]
    [InlineData("<text:sender-company text:fixed=\"true\">a</text:sender-company>", CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria)]
    [InlineData("<text:file-name text:display=\"full\">a</text:file-name>", CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria)]
    [InlineData("<text:file-name text:display=\"path\">a</text:file-name>", CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria)]
    [InlineData("<text:file-name>a</text:file-name>", CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria)]
    [InlineData("<text:a xlink:href=\"file:///home/pasta/a.odt\"/>", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("<text:a xlink:href=\"../a.odt\"/>", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("<text:a xlink:href=\"/home/pasta/a.odt\"/>", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("<draw:frame><draw:image xlink:href=\"//servidor/pasta/foto.png\"/></draw:frame>", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("<table:table table:formula=\"of:=['file:///home/a.ods'#$Plan1.A1]\"/>", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("<office:dde-source office:dde-topic=\"/home/a.ods\"/>", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("<draw:object-ole xlink:href=\"./Object 1\"/>", CausaDaAutoriaNaoRetirada.ConteudoIncorporado)]
    public void ConteudoQueImpede_Recusa(string corpo, CausaDaAutoriaNaoRetirada esperada) =>
        PacoteLido.Causa(OpenDocument, Odt(corpo).Montar()).Should().Be(esperada);

    [Theory(DisplayName = "O resultado que ainda traz o caminho de um arquivo não passa na conferência")]
    [InlineData("<text:a xlink:href=\"/home/pasta/a.odt\"/>")]
    [InlineData("<text:a xlink:href=\"//servidor/pasta/a.odt\"/>")]
    public void ResultadoComCaminho_NaoEConferido(string corpo) =>
        OpenDocument.Conferir(new MemoryStream(Odt().Montar()), new MemoryStream(Odt(corpo).Montar()), CancellationToken.None)
            .Should().Be(CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo);

    [Theory(DisplayName = "O pacote assinado ou com versões guardadas é recusado")]
    [InlineData("META-INF/documentsignatures.xml", CausaDaAutoriaNaoRetirada.Assinado)]
    [InlineData("META-INF/macrosignatures.xml", CausaDaAutoriaNaoRetirada.Assinado)]
    [InlineData("VersionList.xml", CausaDaAutoriaNaoRetirada.ConteudoIncorporado)]
    [InlineData("Versions/Version1", CausaDaAutoriaNaoRetirada.ConteudoIncorporado)]
    public void ParteQueImpede_Recusa(string parte, CausaDaAutoriaNaoRetirada esperada) =>
        PacoteLido.Causa(OpenDocument, Odt().Com(parte, "<a/>").Montar()).Should().Be(esperada);

    [Fact(DisplayName = "O documento com senha é recusado como protegido")]
    public void DocumentoCifrado_Recusa() =>
        PacoteLido.Causa(OpenDocument, Odt().ComNoManifesto("<manifest:file-entry manifest:full-path=\"a\"><manifest:encryption-data/></manifest:file-entry>").Montar())
            .Should().Be(CausaDaAutoriaNaoRetirada.Protegido);

    [Fact(DisplayName = "O pacote sem manifesto é recusado como ilegível")]
    public void SemManifesto_Recusa() =>
        PacoteLido.Causa(OpenDocument, ArquivosDeModeloDeTeste.Odt(comManifesto: false)).Should().Be(CausaDaAutoriaNaoRetirada.EstruturaInvalida);
}
