namespace Unifesspa.UniPlus.ArquivosEnviados.UnitTests;

using System.IO.Compression;
using System.Text;

using AwesomeAssertions;

public sealed class SintaxeDeFluxosPdfTests
{
    [Fact]
    public void Conferir_ComentarioAntesDeFluxoExecutavel_Recusa() =>
        Conferir(Juntar("%PDF-1.7\n% <<\n"u8.ToArray(), FluxoDeObjetos("/JavaScript"))).Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);

    [Fact]
    public void Conferir_NomesEmStringEComentario_Aceita() =>
        Conferir("%PDF-1.7\n(<< /JS)\n% /JavaScript\n"u8.ToArray()).Should().Be(VeredictoDoConteudo.Valido);

    [Fact]
    public void Conferir_ImagemComMarcadorFalso_AceitaEMantemLeituraDoFluxoSeguinte()
    {
        byte[] imagem = "imagem /JS \nendstream falso"u8.ToArray();
        byte[] pdf = Juntar(Encoding.ASCII.GetBytes($"%PDF-1.7\n<< /Length {imagem.Length} >>\nstream\n"), imagem, "\nendstream\n"u8.ToArray());
        Conferir(pdf).Should().Be(VeredictoDoConteudo.Valido);
        Conferir(Juntar(pdf, FluxoDeObjetos("/JavaScript"))).Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);
    }

    [Theory]
    [InlineData("seguro", VeredictoDoConteudo.Valido)]
    [InlineData("/JavaScript", VeredictoDoConteudo.ContemConteudoExecutavel)]
    public void Conferir_FiltroComNomeCodificado_Inspeciona(string conteudo, VeredictoDoConteudo esperado) =>
        Conferir(Juntar("%PDF-1.7\n"u8.ToArray(), FluxoDeObjetos(conteudo, "/F#69lter /Flate#44ecode"))).Should().Be(esperado);

    [Fact]
    public void Conferir_ParametrosComFluxoValido_Recusa() =>
        Conferir(Juntar("%PDF-1.7\n"u8.ToArray(), FluxoDeObjetos("seguro", "/Filter /FlateDecode /DecodeParms << >>"))).Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);

    private static byte[] FluxoDeObjetos(string conteudo, string filtro = "/Filter /FlateDecode")
    {
        using MemoryStream saida = new();
        saida.Write(Encoding.ASCII.GetBytes($"<< /N 1 /First 4 {filtro} >>\nstream\n"));
        using (ZLibStream zip = new(saida, CompressionLevel.Optimal, true)) { zip.Write(Encoding.ASCII.GetBytes(conteudo)); }
        saida.Write("\nendstream\n"u8);
        return saida.ToArray();
    }

    private static byte[] Juntar(params byte[][] partes) => partes.SelectMany(static parte => parte).ToArray();
    private static VeredictoDoConteudo Conferir(byte[] pdf) => ConteudoDoArquivo.Conferir(FormatoDeArquivo.Pdf, pdf);
}
