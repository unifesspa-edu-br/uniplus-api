namespace Unifesspa.UniPlus.ArquivosEnviados.UnitTests;

using System.IO.Compression;

using AwesomeAssertions;

public sealed class ConteudoDoArquivoTests
{
    [Theory]
    [InlineData(FormatoDeArquivo.Docx)]
    [InlineData(FormatoDeArquivo.Xlsx)]
    [InlineData(FormatoDeArquivo.Odt)]
    [InlineData(FormatoDeArquivo.Ods)]
    public void Conferir_PacoteDoFormato_Valido(FormatoDeArquivo formato) =>
        ConteudoDoArquivo.Conferir(formato, Pacote(formato)).Should().Be(VeredictoDoConteudo.Valido);

    [Theory]
    [InlineData(FormatoDeArquivo.Docx, FormatoDeArquivo.Xlsx)]
    [InlineData(FormatoDeArquivo.Xlsx, FormatoDeArquivo.Docx)]
    [InlineData(FormatoDeArquivo.Odt, FormatoDeArquivo.Ods)]
    [InlineData(FormatoDeArquivo.Ods, FormatoDeArquivo.Odt)]
    [InlineData(FormatoDeArquivo.Pdf, FormatoDeArquivo.Docx)]
    public void Conferir_ConteudoDeOutroFormato_Diverge(FormatoDeArquivo declarado, FormatoDeArquivo conteudo) =>
        ConteudoDoArquivo.Conferir(declarado, Pacote(conteudo)).Should().Be(VeredictoDoConteudo.Diverge);

    [Theory]
    [InlineData(FormatoDeArquivo.Docx)]
    [InlineData(FormatoDeArquivo.Xlsx)]
    [InlineData(FormatoDeArquivo.Odt)]
    [InlineData(FormatoDeArquivo.Ods)]
    public void Conferir_PacoteComMacro_Recusa(FormatoDeArquivo formato) =>
        ConteudoDoArquivo.Conferir(formato, Pacote(formato, true)).Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);

    [Theory]
    [InlineData("%PDF-1.7", VeredictoDoConteudo.Valido)]
    [InlineData("sem assinatura", VeredictoDoConteudo.Diverge)]
    public void Conferir_Pdf_ConfereAssinatura(string texto, VeredictoDoConteudo esperado) =>
        ConteudoDoArquivo.Conferir(FormatoDeArquivo.Pdf, System.Text.Encoding.ASCII.GetBytes(texto)).Should().Be(esperado);

    [Theory]
    [InlineData(FormatoDeArquivo.Docx)]
    [InlineData(FormatoDeArquivo.Xlsx)]
    [InlineData(FormatoDeArquivo.Odt)]
    [InlineData(FormatoDeArquivo.Ods)]
    [InlineData(FormatoDeArquivo.Pdf)]
    public void DoTipoDeMidia_TipoConhecido_RetornaFormato(FormatoDeArquivo formato) =>
        FormatosDeArquivo.DoTipoDeMidia($"  {FormatosDeArquivo.TipoDeMidia(formato).ToUpperInvariant()}  ").Should().Be(formato);

    private static byte[] Pacote(FormatoDeArquivo formato, bool macro = false)
    {
        using MemoryStream memoria = new();
        using (ZipArchive pacote = new(memoria, ZipArchiveMode.Create, true))
        {
            if (formato is FormatoDeArquivo.Odt or FormatoDeArquivo.Ods) { CriarOpenDocument(pacote, formato, macro); }
            else { CriarOffice(pacote, formato, macro); }
        }

        return memoria.ToArray();
    }

    private static void CriarOpenDocument(ZipArchive pacote, FormatoDeArquivo formato, bool macro)
    {
        Escrever(pacote, "mimetype", FormatosDeArquivo.TipoDeMidia(formato), CompressionLevel.NoCompression);
        Escrever(pacote, "content.xml", "<document/>");
        Escrever(pacote, "META-INF/manifest.xml", "<manifest/>");
        if (macro) { Escrever(pacote, "Basic/macro", "macro"); }
    }

    private static void CriarOffice(ZipArchive pacote, FormatoDeArquivo formato, bool macro)
    {
        string tipo = formato == FormatoDeArquivo.Docx ? "wordprocessingml.document" : "spreadsheetml.sheet";
        Escrever(pacote, "_rels/.rels", "<Relationships><Relationship Type=\"a/officeDocument\" Target=\"document.xml\" /></Relationships>");
        Escrever(pacote, "[Content_Types].xml", $"<Types><Override PartName=\"/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.{tipo}.main+xml\" /></Types>");
        Escrever(pacote, "document.xml", "conteudo");
        if (macro) { Escrever(pacote, "vbaProject.bin", "macro"); }
    }

    private static void Escrever(ZipArchive pacote, string nome, string texto, CompressionLevel compressao = CompressionLevel.Optimal)
    {
        using StreamWriter escritor = new(pacote.CreateEntry(nome, compressao).Open(), new System.Text.UTF8Encoding(false));
        escritor.Write(texto);
    }
}
