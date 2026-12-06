namespace Unifesspa.UniPlus.ArquivosEnviados.UnitTests;

using System.IO.Compression;
using System.Text;

using AwesomeAssertions;

public sealed class ConteudoExecutavelDoPdfTests
{
    [Theory]
    [InlineData("JavaScript")]
    [InlineData("JS")]
    [InlineData("Launch")]
    [InlineData("EmbeddedFile")]
    [InlineData("EmbeddedFiles")]
    [InlineData("RichMedia")]
    [InlineData("XFA")]
    [InlineData("SubmitForm")]
    [InlineData("ImportData")]
    [InlineData("J#61vaScript")]
    public void Conferir_NomeExecutavel_Recusa(string nome) => Conferir($"%PDF-1.7\n/{nome}").Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);

    [Theory]
    [InlineData("%PDF-1.7")]
    [InlineData("%PDF-1.7\n/JSx")]
    [InlineData("%PDF-1.7\n/OpenAction << /S /GoTo >>")]
    [InlineData("%PDF-1.7\n/URI /GoToR /GoToE /AA")]
    [InlineData("%PDF-1.7\n/Encrypt 1 0 R")]
    public void Conferir_PdfSemConteudoExecutavel_Aceita(string pdf) => Conferir(pdf).Should().Be(VeredictoDoConteudo.Valido);

    [Fact]
    public void Conferir_FluxoDeObjetosComPrograma_Recusa() =>
        ConteudoDoArquivo.Conferir(FormatoDeArquivo.Pdf, PdfComFluxo("/JavaScript", "/FlateDecode")).Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);

    [Fact]
    public void Conferir_FluxoDeObjetosComFiltroNaoAceito_Recusa() =>
        ConteudoDoArquivo.Conferir(FormatoDeArquivo.Pdf, PdfComFluxo("seguro", "/LZWDecode")).Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);

    [Fact]
    public void Conferir_FluxoDeObjetosIlegivel_Recusa() =>
        Conferir("%PDF-1.7\n<< /N 1 /First 2 /Filter /FlateDecode >>\nstream\nilegivel\nendstream").Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);

    [Fact]
    public void Conferir_FluxoDeObjetosAcimaDoLimite_Recusa() =>
        ConteudoDoArquivo.Conferir(FormatoDeArquivo.Pdf, PdfComFluxo(new string('a', (10 * 1024 * 1024) + 1), "[/FlateDecode]")).Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);

    [Fact]
    public void Conferir_FluxoDeObjetosSeguro_Aceita() =>
        ConteudoDoArquivo.Conferir(FormatoDeArquivo.Pdf, PdfComFluxo("1 0 << /Type /Page >>", "[/FlateDecode]")).Should().Be(VeredictoDoConteudo.Valido);

    [Fact]
    public void Conferir_AtualizacaoIncrementalComPrograma_Recusa() =>
        Conferir("%PDF-1.7\n%%EOF\n1 0 obj << /JS >> endobj\n%%EOF").Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);

    [Fact]
    public void Conferir_FluxoComParametrosDeDecodificacao_Recusa() =>
        Conferir("%PDF-1.7\n<< /N 1 /First 2 /Filter /FlateDecode /DecodeParms << >> >>\nstream\nx\nendstream").Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);

    [Fact]
    public void Conferir_FluxoComprimidoQueNaoEhDeObjetos_Aceita() =>
        Conferir("%PDF-1.7\n<< /Filter /LZWDecode >>\nstream\nx\nendstream").Should().Be(VeredictoDoConteudo.Valido);

    [Fact]
    public void Conferir_QuantidadeDeFluxosAcimaDoLimite_Recusa()
    {
        byte[] fluxo = PdfComFluxo("seguro", "/FlateDecode");
        byte[] pdf = Enumerable.Range(0, 101).SelectMany(_ => fluxo).ToArray();
        ConteudoDoArquivo.Conferir(FormatoDeArquivo.Pdf, pdf).Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);
    }

    private static VeredictoDoConteudo Conferir(string texto) => ConteudoDoArquivo.Conferir(FormatoDeArquivo.Pdf, Encoding.ASCII.GetBytes(texto));

    private static byte[] PdfComFluxo(string texto, string filtro)
    {
        using MemoryStream saida = new();
        saida.Write(Encoding.ASCII.GetBytes($"%PDF-1.7\n<< /N 1 /First 4 /Filter {filtro} >>\nstream\n"));
        using (ZLibStream zip = new(saida, CompressionLevel.Optimal, leaveOpen: true)) { zip.Write(Encoding.ASCII.GetBytes(texto)); }
        saida.Write("\nendstream\n%%EOF"u8);
        return saida.ToArray();
    }
}
