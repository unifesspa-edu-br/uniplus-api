namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Storage;

using Unifesspa.UniPlus.Infrastructure.Core.Storage;

public sealed class ContentDispositionParaBaixarTests
{
    [Theory]
    [InlineData("a\"b.pdf", "attachment; filename*=UTF-8''a%22b.pdf")]
    [InlineData("a;b.pdf", "attachment; filename*=UTF-8''a%3Bb.pdf")]
    [InlineData("ação.pdf", "attachment; filename*=UTF-8''a%C3%A7%C3%A3o.pdf")]
    [InlineData("ac\u0327a\u0303o.pdf", "attachment; filename*=UTF-8''ac%CC%A7a%CC%83o.pdf")]
    [InlineData("a\rb.pdf", "attachment; filename*=UTF-8''a%0Db.pdf")]
    [InlineData("a\nb.pdf", "attachment; filename*=UTF-8''a%0Ab.pdf")]
    [InlineData("a\r\nb.pdf", "attachment; filename*=UTF-8''a%0D%0Ab.pdf")]
    [InlineData("a'b.pdf", "attachment; filename*=UTF-8''a%27b.pdf")]
    [InlineData("a(b)*.pdf", "attachment; filename*=UTF-8''a%28b%29%2A.pdf")]
    [InlineData("Arquivo 1.pdf", "attachment; filename*=UTF-8''Arquivo%201.pdf")]
    public void Com_NomeDeArquivo_CodificaCaracteresNaDisposicao(string nome, string esperado)
    {
        Assert.Equal(esperado, ContentDispositionParaBaixar.Com(nome));
    }

    [Fact]
    public void Com_CaracteresDeControleESeparadores_MantemUmUnicoSeparadorSemAspasOuQuebras()
    {
        string disposicao = ContentDispositionParaBaixar.Com("a\";\r\nb.pdf");

        Assert.Equal("attachment; filename*=UTF-8''a%22%3B%0D%0Ab.pdf", disposicao);
        Assert.Equal(1, disposicao.Count(caractere => caractere == ';'));
        Assert.DoesNotContain('"', disposicao);
        Assert.DoesNotContain('\r', disposicao);
        Assert.DoesNotContain('\n', disposicao);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Com_NomeNuloVazioOuEmBranco_LancaArgumentException(string? nome)
    {
        ArgumentException excecao = Assert.ThrowsAny<ArgumentException>(() => ContentDispositionParaBaixar.Com(nome!));

        Assert.Equal("nomeDeApresentacao", excecao.ParamName);
    }
}
