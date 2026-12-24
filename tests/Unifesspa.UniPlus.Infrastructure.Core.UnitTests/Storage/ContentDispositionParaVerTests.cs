namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Storage;

using Unifesspa.UniPlus.Infrastructure.Core.Storage;

public sealed class ContentDispositionParaVerTests
{
    [Theory(DisplayName = "PDF, JPEG e PNG abrem no navegador")]
    [InlineData("application/pdf")]
    [InlineData("image/jpeg")]
    [InlineData("image/png")]
    public void Com_TipoExibidoNoNavegador_Inline(string tipoDeMidia) =>
        Assert.Equal("inline; filename*=UTF-8''Arquivo%201", ContentDispositionParaVer.Com("Arquivo 1", tipoDeMidia));

    [Theory(DisplayName = "Qualquer outro tipo é baixado, mesmo quando se pede para ver")]
    [InlineData("text/html")]
    [InlineData("image/svg+xml")]
    [InlineData("application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("")]
    public void Com_OutroTipo_Attachment(string tipoDeMidia) =>
        Assert.Equal("attachment; filename*=UTF-8''Arquivo%201", ContentDispositionParaVer.Com("Arquivo 1", tipoDeMidia));

    [Fact(DisplayName = "Aspas, ponto e vírgula e quebra de linha no nome não injetam parâmetro nem cabeçalho")]
    public void Com_NomeComAspasEQuebraDeLinha_NaoInjetaCabecalho()
    {
        string disposicao = ContentDispositionParaVer.Com("a\";\r\nb.pdf", "application/pdf");

        Assert.Equal("inline; filename*=UTF-8''a%22%3B%0D%0Ab.pdf", disposicao);
    }
}
