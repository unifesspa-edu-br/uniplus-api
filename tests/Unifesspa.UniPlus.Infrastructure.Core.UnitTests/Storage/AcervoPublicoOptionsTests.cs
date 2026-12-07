namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Storage;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Storage;

public sealed class AcervoPublicoOptionsTests
{
    [Theory]
    [InlineData("https://example.com/acervo", "documentos/arquivo.pdf")]
    [InlineData("https://example.com/acervo/", "documentos/arquivo.pdf")]
    [InlineData("https://example.com/acervo/", "/documentos/arquivo.pdf")]
    public void EnderecoDe_BaseEChaveValidas_RetornaEndereco(string enderecoBase, string chave)
    {
        AcervoPublicoOptions opcoes = new() { EnderecoBase = enderecoBase };

        Uri endereco = opcoes.EnderecoDe(chave);

        endereco.OriginalString.Should().Be("https://example.com/acervo/documentos/arquivo.pdf");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void EnderecoDe_BaseAusente_LancaInvalidOperationException(string? enderecoBase)
    {
        AcervoPublicoOptions opcoes = new() { EnderecoBase = enderecoBase };

        Action montar = () => opcoes.EnderecoDe("arquivo.pdf");

        montar.Should().Throw<InvalidOperationException>()
            .WithMessage("AcervoPublico:EnderecoBase não configurado — obrigatório para divulgar o link de documento do acervo.");
    }

    [Fact]
    public void EnderecoDe_ChaveVazia_LancaArgumentException()
    {
        AcervoPublicoOptions opcoes = new() { EnderecoBase = "https://example.com/acervo" };

        Action montar = () => opcoes.EnderecoDe(string.Empty);

        montar.Should().Throw<ArgumentException>().WithParameterName("chave");
    }
}
