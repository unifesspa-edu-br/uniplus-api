namespace Unifesspa.UniPlus.ArquivosEnviados.UnitTests;

using System.IO.Compression;
using System.Text;

using AwesomeAssertions;

public sealed class ConteudoExecutavelDosPacotesTests
{
    [Theory]
    [InlineData("word/activeX/control.xml")]
    [InlineData("xl/macrosheets/sheet.xml")]
    [InlineData("xl/dialogsheets/sheet.xml")]
    [InlineData("word/embeddings/oleObject1.bin")]
    [InlineData("word/embeddings/outro.bin")]
    [InlineData("word/embeddings/a.docm")]
    [InlineData("word/embeddings/a.xlsm")]
    [InlineData("word/embeddings/a.pptm")]
    public void Conferir_ParteOfficeExecutavel_Recusa(string entrada)
    {
        foreach (FormatoDeArquivo formato in new[] { FormatoDeArquivo.Docx, FormatoDeArquivo.Xlsx })
        {
            Conferir(formato, entrada).Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);
        }
    }

    [Theory]
    [InlineData("application/vnd.ms-excel.macrosheet+xml")]
    [InlineData("application/vnd.ms-excel.dialogsheet+xml")]
    public void Conferir_TipoDePlanilhaExecutavel_Recusa(string tipo) =>
        Conferir(FormatoDeArquivo.Xlsx, tipoExtra: tipo).Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);

    [Fact]
    public void Conferir_GraficoComPlanilhaEmbutida_Aceita()
    {
        using MemoryStream planilha = new();
        using (ZipArchive xlsx = new(planilha, ZipArchiveMode.Create, true))
        {
            Escrever(xlsx, "[Content_Types].xml", "<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Override PartName='/xl/workbook.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml'/></Types>");
            Escrever(xlsx, "xl/workbook.xml", "<workbook xmlns='http://schemas.openxmlformats.org/spreadsheetml/2006/main'><sheets/></workbook>");
        }
        using MemoryStream documento = new();
        using (ZipArchive docx = new(documento, ZipArchiveMode.Create, true))
        {
            CriarOffice(docx, FormatoDeArquivo.Docx, "word/charts/chart1.xml", null);
            using Stream entrada = docx.CreateEntry("word/embeddings/Planilha1.xlsx").Open();
            entrada.Write(planilha.ToArray());
        }
        ConteudoDoArquivo.Conferir(FormatoDeArquivo.Docx, documento.ToArray()).Should().Be(VeredictoDoConteudo.Valido);
    }

    [Theory]
    [InlineData(FormatoDeArquivo.Odt)]
    [InlineData(FormatoDeArquivo.Ods)]
    public void Conferir_OpenDocumentComEstruturaDoLibreOffice_Aceita(FormatoDeArquivo formato)
    {
        using MemoryStream memoria = new();
        using (ZipArchive zip = new(memoria, ZipArchiveMode.Create, true))
        {
            string tipo = FormatosDeArquivo.TipoDeMidia(formato);
            Escrever(zip, "mimetype", tipo, CompressionLevel.NoCompression);
            Escrever(zip, "META-INF/manifest.xml", $"<manifest:manifest xmlns:manifest='urn:oasis:names:tc:opendocument:xmlns:manifest:1.0'><manifest:file-entry manifest:full-path='/' manifest:media-type='{tipo}'/></manifest:manifest>");
            const string ns = "xmlns:office='urn:oasis:names:tc:opendocument:xmlns:office:1.0'";
            Escrever(zip, "content.xml", $"<office:document-content {ns}><office:scripts/><office:font-face-decls/><office:body/></office:document-content>");
            Escrever(zip, "styles.xml", $"<office:document-styles {ns}><office:font-face-decls/><office:styles/></office:document-styles>");
            Escrever(zip, "meta.xml", $"<office:document-meta {ns}><office:meta/></office:document-meta>");
            Escrever(zip, "settings.xml", $"<office:document-settings {ns}><office:settings/></office:document-settings>");
        }
        ConteudoDoArquivo.Conferir(formato, memoria.ToArray()).Should().Be(VeredictoDoConteudo.Valido);
    }

    [Theory]
    [InlineData(FormatoDeArquivo.Odt, "content.xml", "<script:event-listener/>")]
    [InlineData(FormatoDeArquivo.Ods, "styles.xml", "<script:event-listener/>")]
    [InlineData(FormatoDeArquivo.Odt, "styles.xml", "<office:script/>")]
    [InlineData(FormatoDeArquivo.Ods, "content.xml", "<office:script/>")]
    [InlineData(FormatoDeArquivo.Odt, "META-INF/manifest.xml", "<manifest:file-entry manifest:media-type='application/vnd.sun.star.oleobject'/>")]
    [InlineData(FormatoDeArquivo.Ods, "META-INF/manifest.xml", "<manifest:file-entry manifest:media-type='application/vnd.sun.star.oleobject'/>")]
    public void Conferir_OpenDocumentComConteudoExecutavel_Recusa(FormatoDeArquivo formato, string parte, string xml) =>
        Conferir(formato, parte, xml).Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);

    [Theory]
    [InlineData(FormatoDeArquivo.Odt)]
    [InlineData(FormatoDeArquivo.Ods)]
    public void Conferir_OpenDocumentComScriptsVazio_Aceita(FormatoDeArquivo formato) =>
        Conferir(formato, "content.xml", "<office:scripts/>").Should().Be(VeredictoDoConteudo.Valido);

    [Theory]
    [InlineData("content.xml")]
    [InlineData("styles.xml")]
    [InlineData("META-INF/manifest.xml")]
    [InlineData("CONTENT.XML")]
    public void Conferir_OpenDocumentComParteDuplicada_Recusa(string parte)
    {
        using MemoryStream memoria = new();
        using (ZipArchive zip = new(memoria, ZipArchiveMode.Create, true))
        {
            CriarOpenDocument(zip, FormatoDeArquivo.Odt, null, null);
            Escrever(zip, parte, "<root/>");
        }

        ConteudoDoArquivo.Conferir(FormatoDeArquivo.Odt, memoria.ToArray())
            .Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);
    }

    [Fact]
    public void Conferir_OpenDocumentComPartesAcimaDoLimiteAcumulado_Recusa()
    {
        using MemoryStream memoria = new();
        using (ZipArchive zip = new(memoria, ZipArchiveMode.Create, true))
        {
            Escrever(zip, "mimetype", FormatosDeArquivo.TipoDeMidia(FormatoDeArquivo.Odt), CompressionLevel.NoCompression);
            string xml = $"<root>{new string('a', 6 * 1024 * 1024)}</root>";
            Escrever(zip, "content.xml", xml);
            Escrever(zip, "styles.xml", xml);
            Escrever(zip, "META-INF/manifest.xml", "<root/>");
        }

        ConteudoDoArquivo.Conferir(FormatoDeArquivo.Odt, memoria.ToArray())
            .Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);
    }

    private static VeredictoDoConteudo Conferir(FormatoDeArquivo formato, string? parte = null, string? xml = null, string? tipoExtra = null)
    {
        using MemoryStream memoria = new();
        using (ZipArchive zip = new(memoria, ZipArchiveMode.Create, true))
        {
            if (formato is FormatoDeArquivo.Odt or FormatoDeArquivo.Ods) { CriarOpenDocument(zip, formato, parte, xml); }
            else { CriarOffice(zip, formato, parte, tipoExtra); }
        }

        return ConteudoDoArquivo.Conferir(formato, memoria.ToArray());
    }

    private static void CriarOpenDocument(ZipArchive zip, FormatoDeArquivo formato, string? parte, string? xml)
    {
        Escrever(zip, "mimetype", FormatosDeArquivo.TipoDeMidia(formato), CompressionLevel.NoCompression);
        foreach (string nome in new[] { "content.xml", "styles.xml", "META-INF/manifest.xml" })
        {
            string conteudo = nome == parte ? xml! : "";
            Escrever(zip, nome, $"<root xmlns:office='urn:oasis:names:tc:opendocument:xmlns:office:1.0' xmlns:script='urn:oasis:names:tc:opendocument:xmlns:script:1.0' xmlns:manifest='urn:oasis:names:tc:opendocument:xmlns:manifest:1.0'>{conteudo}</root>");
        }
    }

    private static void CriarOffice(ZipArchive zip, FormatoDeArquivo formato, string? parte, string? tipoExtra)
    {
        string tipo = formato == FormatoDeArquivo.Docx ? "wordprocessingml.document" : "spreadsheetml.sheet";
        Escrever(zip, "_rels/.rels", "<Relationships><Relationship Type='a/officeDocument' Target='document.xml'/></Relationships>");
        Escrever(zip, "[Content_Types].xml", $"<Types><Override PartName='/document.xml' ContentType='application/vnd.openxmlformats-officedocument.{tipo}.main+xml'/><Default ContentType='{tipoExtra}'/></Types>");
        Escrever(zip, "document.xml", "<document/>");
        if (parte is not null) { Escrever(zip, parte, "dados"); }
    }

    private static void Escrever(ZipArchive zip, string nome, string conteudo, CompressionLevel nivel = CompressionLevel.Optimal)
    {
        using StreamWriter escritor = new(zip.CreateEntry(nome, nivel).Open(), new UTF8Encoding(false));
        escritor.Write(conteudo);
    }
}
