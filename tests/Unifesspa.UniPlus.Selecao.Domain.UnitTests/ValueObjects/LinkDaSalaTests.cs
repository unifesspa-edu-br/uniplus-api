namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LinkDaSalaTests
{
    [Theory]
    [InlineData("http://salas.exemplo.test/a")]
    [InlineData("salas.exemplo.test/a")]
    [InlineData("https://")]
    [InlineData("https://pessoa@salas.exemplo.test/a")]
    [InlineData("https://pessoa:segredo@salas.exemplo.test/a")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Ler_LinkNaoAceito_DevolveNulo(string? texto) => LinkDaSala.Ler(texto).Should().BeNull();

    [Theory]
    [InlineData(2048, true)]
    [InlineData(2049, false)]
    public void Ler_TamanhoDoLink_RespeitaOLimite(int tamanho, bool aceito)
    {
        const string inicio = "https://salas.exemplo.test/";
        (LinkDaSala.Ler(inicio + new string('a', tamanho - inicio.Length)) is not null).Should().Be(aceito);
    }

    [Fact]
    public void Ler_EspacosEServidorEmMaiusculas_NormalizaSemMudarOCaminho() =>
        LinkDaSala.Ler(" HTTPS://SALAS.exemplo.test/Abc?senha=1 ")!.ParaTexto().Should().Be("https://salas.exemplo.test/Abc?senha=1");

    [Fact]
    public void ToString_NaoMostraOLink() =>
        LinkDaSala.Ler("https://salas.exemplo.test/abc")!.ToString().Should().Be(nameof(LinkDaSala));

    [Fact]
    public void DeBytes_ComOsBytesDoLink_RecompoeOMesmoLink()
    {
        LinkDaSala link = LinkDaSala.Ler("https://salas.exemplo.test/sala-é?x=1")!;
        LinkDaSala.DeBytes(link.ParaBytes()).ParaTexto().Should().Be("https://salas.exemplo.test/sala-é?x=1");
    }

    [Fact]
    public void DeBytes_ConteudoQueNaoELink_LancaSemMostrarOConteudo()
    {
        Action recompor = () => LinkDaSala.DeBytes("conteudo-estranho"u8.ToArray());
        recompor.Should().Throw<ArgumentException>().Which.Message.Should().NotContain("conteudo-estranho");
    }
}
