namespace Unifesspa.UniPlus.Verificador.UnitTests.Autoria;

using AwesomeAssertions;

using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Autoria;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Verificador.UnitTests.Cenarios.DocumentoDoOfficeBuilder;

public sealed class RecusasDoOfficeTests
{
    private static readonly AutoriaNoOffice Office = new();

    [Theory(DisplayName = "O documento assinado ou com outro documento dentro é recusado")]
    [InlineData("http://schemas.openxmlformats.org/package/2006/relationships/digital-signature/origin", CausaDaAutoriaNaoRetirada.Assinado)]
    [InlineData(Relacoes + "/oleObject", CausaDaAutoriaNaoRetirada.ConteudoIncorporado)]
    [InlineData(Relacoes + "/package", CausaDaAutoriaNaoRetirada.ConteudoIncorporado)]
    [InlineData(Relacoes + "/aFChunk", CausaDaAutoriaNaoRetirada.ConteudoIncorporado)]
    [InlineData("http://purl.oclc.org/ooxml/officeDocument/relationships/oleObject", CausaDaAutoriaNaoRetirada.ConteudoIncorporado)]
    public void RelacaoQueImpede_Recusa(string relacao, CausaDaAutoriaNaoRetirada esperada) =>
        PacoteLido.Causa(Office, Docx().Com("word/embeddings/a.bin", "a", relacao: relacao).Montar()).Should().Be(esperada);

    [Theory(DisplayName = "O vínculo com outro arquivo é recusado; com um endereço da internet, aceito")]
    [InlineData("file:///C:\\Users\\pasta\\a.xlsx", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("FILE://servidor/a.xlsx", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("C:\\Users\\pasta\\a.xlsx", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("\\\\servidor\\pasta\\a.xlsx", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("../pasta/a.xlsx", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("/home/pasta/a.xlsx", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("//servidor/pasta/a.xlsx", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("./pasta/a.xlsx", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("\\pasta\\a.xlsx", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("portal.exemplo.br", null)]
    [InlineData("https://www.unifesspa.edu.br/a?b=c:/d", null)]
    [InlineData("www.unifesspa.edu.br", null)]
    [InlineData("mailto:ceps@exemplo.test", null)]
    public void VinculoExterno_RecusaSoOutroArquivo(string destino, CausaDaAutoriaNaoRetirada? esperada) =>
        PacoteLido.Causa(Office, Xlsx().ComRelacao($"{Relacoes}/hyperlink", destino, "External").Montar()).Should().Be(esperada);

    [Theory(DisplayName = "A conexão de dados com um arquivo é recusada; com um endereço da internet, aceita")]
    [InlineData("odcFile", "C:\\Users\\pasta\\a.odc", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("odcFile", "/home/pasta/a.odc", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("odcFile", "//servidor/pasta/a.odc", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("odcFile", "./pasta/a.odc", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("sourceFile", "/home/pasta/a.xlsx", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("sourceFile", "//servidor/pasta/a.xlsx", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("sourceFile", "./pasta/a.xlsx", CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo)]
    [InlineData("odcFile", "https://dados.exemplo.test/a.odc", null)]
    [InlineData("sourceFile", "portal.exemplo.br", null)]
    public void ConexaoDeDados_RecusaSoArquivo(string atributo, string arquivo, CausaDaAutoriaNaoRetirada? esperada) =>
        PacoteLido.Causa(Office, ComConexao(atributo, arquivo)).Should().Be(esperada);

    [Theory(DisplayName = "O resultado que ainda traz o caminho de um arquivo não passa na conferência")]
    [InlineData("/home/pasta/a.xlsx")]
    [InlineData("//servidor/pasta/a.xlsx")]
    [InlineData("./pasta/a.xlsx")]
    public void ResultadoComCaminho_NaoEConferido(string destino)
    {
        byte[][] resultados =
        [
            Xlsx().ComRelacao($"{Relacoes}/hyperlink", destino, "External").Montar(),
            ComConexao("odcFile", destino),
            ComConexao("sourceFile", destino),
        ];

        resultados.Select(static resultado => Office.Conferir(new MemoryStream(Xlsx().Montar()), new MemoryStream(resultado), CancellationToken.None))
            .Should().AllBeEquivalentTo(CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo);
    }

    [Fact(DisplayName = "O pacote que não declara os tipos das partes é recusado como ilegível")]
    public void SemTiposDeclarados_Recusa() =>
        PacoteLido.Causa(Office, ArquivosDeModeloDeTeste.ComPartes([("word/document.xml", "<a/>")])).Should().Be(CausaDaAutoriaNaoRetirada.EstruturaInvalida);

    [Theory(DisplayName = "O XML com DTD, entidade externa ou malformado é recusado como ilegível")]
    [InlineData("<!DOCTYPE a [<!ENTITY b \"c\">]><a>&b;</a>")]
    [InlineData("<!DOCTYPE a SYSTEM \"https://exemplo.test/a.dtd\"><a/>")]
    [InlineData("<a><b></a>")]
    public void XmlInseguro_Recusa(string conteudo) =>
        PacoteLido.Causa(Office, Docx().Com("word/comments.xml", conteudo).Montar()).Should().Be(CausaDaAutoriaNaoRetirada.EstruturaInvalida);

    [Fact(DisplayName = "A imagem SVG e o desenho antigo do Excel não são lidos como XML e saem iguais")]
    public void SvgEVml_SaemIguais()
    {
        const string Svg = "<!DOCTYPE svg PUBLIC \"-//W3C//DTD SVG 1.1//EN\" \"svg11.dtd\"><svg/>";
        const string Vml = "<xml><div>a<br></div></xml>";
        byte[] original = Xlsx().Com("xl/media/image1.svg", Svg, "image/svg+xml")
            .Com("xl/drawings/vmlDrawing1.vml", Vml, "application/vnd.openxmlformats-officedocument.vmlDrawing").Montar();

        PacoteLido depois = PacoteLido.SemAutoria(Office, original);

        depois.Texto("xl/media/image1.svg").Should().Be(Svg);
        depois.Texto("xl/drawings/vmlDrawing1.vml").Should().Be(Vml);
    }

    private static byte[] ComConexao(string atributo, string arquivo) =>
        Xlsx().ComParteDoExcel("connections", "connections", $"<connection id=\"1\" {atributo}=\"{arquivo}\"/>").Montar();
}
