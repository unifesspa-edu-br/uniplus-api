namespace Unifesspa.UniPlus.Verificador.UnitTests.Autoria;

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

using AwesomeAssertions;

using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Autoria;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Verificador.UnitTests.Cenarios.DocumentoDoOfficeBuilder;

public sealed class RegravacaoDoPacoteTests
{
    private const string Kevin = PersonasDeTeste.NomeKevinCarvalho;
    private const string AlteracaoDeKevin = $"<w:p><w:ins w:id=\"1\" w:author=\"{Kevin}\"><w:r><w:t>Texto</w:t></w:r></w:ins></w:p>";

    private static readonly AutoriaNoOffice Office = new();

    [Fact(DisplayName = "O mesmo original gera os mesmos bytes, e retirar de novo não muda nenhuma parte")]
    public void MesmoOriginal_MesmosBytes()
    {
        byte[] original = Docx(AlteracaoDeKevin).Montar();

        byte[] primeira = PacoteLido.Retirar(Office, original);

        PacoteLido.Retirar(Office, original).Should().Equal(primeira);
        PacoteLido.SemAutoria(Office, primeira).Bytes("word/document.xml").Should().Equal(PacoteLido.De(primeira).Bytes("word/document.xml"));
    }

    [Fact(DisplayName = "As partes sem autoria saem com os mesmos bytes, na mesma ordem")]
    public void PartesSemAutoria_SaemIguais()
    {
        byte[] original = Docx(AlteracaoDeKevin).Com("word/media/image1.png", "\u0089PNG\r\n")
            .ComParteDoWord("styles", "styles", "<w:style   w:type='paragraph' />\r\n").Montar();

        PacoteLido antes = PacoteLido.De(original);
        PacoteLido depois = PacoteLido.SemAutoria(Office, original);

        depois.Nomes.Should().Equal(antes.Nomes);
        depois.Nomes.Where(nome => !depois.Bytes(nome).AsSpan().SequenceEqual(antes.Bytes(nome))).Should().Equal("word/document.xml");
    }

    [Fact(DisplayName = "No XML editado, tudo que não é autoria continua igual: espaços, quebras, caracteres especiais e prefixos")]
    public void XmlEditado_MantemOResto()
    {
        string texto = string.Concat(Enumerable.Repeat("a\U0001F600 &amp; &lt; &#xD; \u00A0é", 2_000));
        string corpo = $"""<!-- nota --><?programa dado?><w:p xmlns:w14="urn:teste:w14" w14:id="a&#xA;b &quot;c&quot;"> <w:r><w:t xml:space="preserve">  {texto}  </w:t><w:t/><w:t></w:t><w:t><![CDATA[<b>]]></w:t></w:r></w:p>""";

        XDocument antes = XDocument.Parse(DoWord("document", corpo + AlteracaoDeKevin), LoadOptions.PreserveWhitespace);
        PacoteLido depois = PacoteLido.SemAutoria(
            Office, Docx().Com("word/glossary.xml", DoWord("document", corpo + AlteracaoDeKevin)).Montar());

        antes.Descendants().Attributes(XName.Get("author", EspacoDoWord)).Single().Value = "Autor";
        SemMarcaDeCdata(depois.Xml("word/glossary.xml")).Should().Be(SemMarcaDeCdata(antes));
        depois.Texto("word/glossary.xml").Should().StartWith("<?xml version=\"1.0\" encoding=\"utf-8\" standalone=\"yes\"?>");
    }

    [Fact(DisplayName = "O XML em UTF-16 é lido pela própria declaração")]
    public void XmlEmUtf16_TambemPerdeONome()
    {
        using MemoryStream arquivo = new();
        arquivo.Write(Docx().Montar());
        using (ZipArchive pacote = new(arquivo, ZipArchiveMode.Update, leaveOpen: true))
        {
            using StreamWriter escritor = new(pacote.CreateEntry("word/comments.xml").Open(), Encoding.Unicode);
            escritor.Write(DoWord("comments", $"<w:comment w:author=\"{Kevin}\"/>").Replace("UTF-8", "UTF-16", StringComparison.Ordinal));
        }

        PacoteLido.SemAutoria(Office, arquivo.ToArray()).Texto("word/comments.xml").Should().Contain("w:author=\"Autor\"").And.NotContain("K\0e\0v");
    }

    [Fact(DisplayName = "No ODF o tipo de mídia vem primeiro e sem compressão, ainda que no original não viesse")]
    public void TipoDeMidia_VemPrimeiroSemCompressao()
    {
        byte[] original = ArquivosDeModeloDeTeste.ComPartes(
            [("META-INF/manifest.xml", "<a/>"), ("mimetype", ArquivosDeModeloDeTeste.ContentTypeOdt)]);

        byte[] resultado = PacoteLido.Retirar(new AutoriaNoOpenDocument(), original);

        Encoding.ASCII.GetString(resultado, 30, 8 + ArquivosDeModeloDeTeste.ContentTypeOdt.Length)
            .Should().Be("mimetype" + ArquivosDeModeloDeTeste.ContentTypeOdt);
    }

    [Fact(DisplayName = "A conferência recusa o resultado que ainda tem autoria")]
    public void ResultadoComAutoria_NaoConfere()
    {
        byte[] original = Docx(AlteracaoDeKevin).Montar();

        Conferir(original, original).Should().Be(CausaDaAutoriaNaoRetirada.ResultadoNaoConferido);
        Conferir(original, PacoteLido.Retirar(Office, original)).Should().BeNull();
    }

    [Fact(DisplayName = "A conferência recusa o resultado em que uma parte sem autoria mudou, faltou ou sobrou")]
    public void ResultadoDiferente_NaoConfere()
    {
        byte[] original = Docx().Com("word/media/a.png", "imagem").Montar();

        Conferir(original, Docx().Com("word/media/a.png", "imagen").Montar()).Should().Be(CausaDaAutoriaNaoRetirada.ResultadoNaoConferido);
        Conferir(original, Docx().Montar()).Should().Be(CausaDaAutoriaNaoRetirada.ResultadoNaoConferido);
        Conferir(original, Docx().Com("word/media/a.png", "imagem").Com("b", "b").Montar()).Should().Be(CausaDaAutoriaNaoRetirada.ResultadoNaoConferido);
    }

    [Fact(DisplayName = "O pedido de parar interrompe a retirada sem devolver causa")]
    public void Cancelamento_Interrompe()
    {
        Action retirar = () => Office.Retirar(new MemoryStream(Docx().Montar()), new MemoryStream(), new CancellationToken(canceled: true));

        retirar.Should().Throw<OperationCanceledException>();
    }

    [Theory(DisplayName = "O pedido de parar no meio de uma parte interrompe ali, sem ler o resto dela")]
    [InlineData(3)]
    [InlineData(4)]
    public void CancelamentoNoMeioDaParte_NaoLeOResto(int leitura)
    {
        // A 1ª leitura conta os bytes, a 2ª acha o tipo da parte, a 3ª lê os começos dos comentários e a 4ª procura a autoria.
        string comentarios = string.Concat(Enumerable.Range(0, 20_000).Select(static numero => $"<comment><text><t>{Resumo(numero)}</t></text></comment>"));
        byte[] original = Xlsx().ComParteDoExcel("comments1", "comments", $"<authors><author>{Kevin}</author></authors>{comentarios}").Montar();
        using ArquivoQueCancelaNaLeitura arquivo = new(original, "xl/comments1.xml", leitura);

        Action retirar = () => Office.Retirar(arquivo, new MemoryStream(), arquivo.Cancelamento);

        retirar.Should().Throw<OperationCanceledException>();
        arquivo.FracaoLida.Should().BeInRange(0.5, 0.75);
    }

    // Um texto que quase não se comprime: a parte ocupa muitos blocos do pacote, e dá para ver onde a leitura parou.
    private static string Resumo(int numero) => Convert.ToHexString(SHA256.HashData(BitConverter.GetBytes(numero)));

    private static CausaDaAutoriaNaoRetirada? Conferir(byte[] original, byte[] resultado) =>
        Office.Conferir(new MemoryStream(original), new MemoryStream(resultado), CancellationToken.None);

    private static string SemMarcaDeCdata(XDocument documento)
    {
        foreach (XCData marcado in documento.DescendantNodes().OfType<XCData>().ToList())
        {
            marcado.ReplaceWith(new XText(marcado.Value));
        }

        return documento.ToString(SaveOptions.DisableFormatting);
    }
}
