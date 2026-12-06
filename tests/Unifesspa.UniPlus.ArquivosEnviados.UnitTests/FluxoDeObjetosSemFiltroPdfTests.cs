namespace Unifesspa.UniPlus.ArquivosEnviados.UnitTests;

using System.Text;

using AwesomeAssertions;

public sealed class FluxoDeObjetosSemFiltroPdfTests
{
    [Theory]
    [InlineData("1 0 << /Type /Page >>", VeredictoDoConteudo.Valido)]
    [InlineData("1 0 << /JavaScript (codigo) >>", VeredictoDoConteudo.ContemConteudoExecutavel)]
    public void Conferir_FluxoDeObjetosSemFiltro_InspecionaConteudo(string corpo, VeredictoDoConteudo esperado)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(corpo);
        byte[] cabecalho = Encoding.ASCII.GetBytes($"%PDF-1.7\n<< /N 1 /First 4 /Length {bytes.Length} >>\nstream\n");
        byte[] pdf = [.. cabecalho, .. bytes, .. "\nendstream\n"u8];
        ConteudoDoArquivo.Conferir(FormatoDeArquivo.Pdf, pdf).Should().Be(esperado);
    }

    [Fact]
    public void Conferir_FluxoSemFiltroComDecodeParms_Recusa()
    {
        byte[] pdf = "%PDF-1.7\n<< /N 1 /First 4 /DecodeParms << >> >>\nstream\nseguro\nendstream\n"u8.ToArray();
        ConteudoDoArquivo.Conferir(FormatoDeArquivo.Pdf, pdf).Should().Be(VeredictoDoConteudo.ContemConteudoExecutavel);
    }
}
