namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Storage;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Storage;

public sealed class ArmazenamentoDosArquivosVerificadosTests
{
    private const string ChaveDoAnexo = "selecao/anexos-do-resultado/processo/arquivo/confirmado.pdf";

    private readonly IStorageService _storage = Substitute.For<IStorageService>();
    private readonly TimeSpan _expiracao = TimeSpan.FromMinutes(5);

    [Fact]
    public async Task GerarUrlDeEnvioAsync_UsaBucketDeEnvioEChaveDoModulo()
    {
        ArmazenamentoDosArquivosVerificados armazenamento = Criar();
        await armazenamento.GerarUrlDeEnvioAsync("configuracao/arquivo", "application/pdf", _expiracao);
        await _storage.Received(1).GerarUrlUploadTemporariaAsync("envio", "configuracao/arquivo", _expiracao, "application/pdf", default);
    }

    [Fact]
    public async Task GerarUrlDeLeituraAsync_CodificaNomeEUsaBucketDefinitivo()
    {
        ArmazenamentoDosArquivosVerificados armazenamento = Criar();
        await armazenamento.GerarUrlDeLeituraAsync("selecao/documentos-a-publicar/arquivo", "ação;\".pdf", _expiracao);
        await _storage.Received(1).GerarUrlTemporariaComDisposicaoAsync("definitivo", "selecao/documentos-a-publicar/arquivo", _expiracao, "attachment; filename*=UTF-8''a%C3%A7%C3%A3o%3B%22.pdf", default);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void GerarUrlDeLeituraAsync_NomeEmBranco_LancaArgumentException(string? nome)
    {
        ArmazenamentoDosArquivosVerificados armazenamento = Criar();
        Assert.ThrowsAny<ArgumentException>(() => { _ = armazenamento.GerarUrlDeLeituraAsync("arquivo", nome!, _expiracao); });
    }

    [Fact]
    public async Task RemoverAsync_UsaBucketDefinitivo()
    {
        ArmazenamentoDosArquivosVerificados armazenamento = Criar();
        await armazenamento.RemoverAsync("configuracao/arquivo");
        await _storage.Received(1).RemoverAsync("definitivo", "configuracao/arquivo", default);
    }

    [Fact]
    public async Task GravarAsync_ChaveDoAnexoDoResultado_GravaNoBucketDefinitivo()
    {
        ReadOnlyMemory<byte> conteudo = new byte[] { 1, 2, 3 };
        using CancellationTokenSource cancelamento = new();

        await Criar().GravarAsync(ChaveDoAnexo, conteudo, "application/pdf", cancelamento.Token);

        await _storage.Received(1).GravarAsync("definitivo", ChaveDoAnexo, conteudo, "application/pdf", cancelamento.Token);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("selecao/anexos-do-resultado/")]
    [InlineData("/selecao/anexos-do-resultado/processo/confirmado.pdf")]
    [InlineData("selecao/anexos-do-resultado/../documentos-da-inscricao/confirmado.pdf")]
    [InlineData("selecao/anexos-do-resultado/processo/..")]
    [InlineData("selecao/anexos-do-resultado-outro/confirmado.pdf")]
    [InlineData("Selecao/Anexos-do-resultado/processo/confirmado.pdf")]
    [InlineData("selecao/documentos-a-publicar/processo/confirmado.pdf")]
    public void GravarAsync_ChaveForaDoCaminho_LancaAntesDeChamarOArmazenamento(string? chave)
    {
        ArmazenamentoDosArquivosVerificados armazenamento = Criar();

        Assert.ThrowsAny<ArgumentException>(() => { _ = armazenamento.GravarAsync(chave!, new byte[] { 1 }, "application/pdf"); });

        Assert.Empty(_storage.ReceivedCalls());
    }

    [Fact]
    public async Task GravarAsync_FalhaDoArmazenamento_PropagaAMesmaExcecao()
    {
        HttpRequestException falha = new("armazenamento indisponível");
        _storage.GravarAsync("definitivo", ChaveDoAnexo, Arg.Any<ReadOnlyMemory<byte>>(), "application/pdf", default)
            .Returns(Task.FromException(falha));

        HttpRequestException propagada = await Assert.ThrowsAsync<HttpRequestException>(
            () => Criar().GravarAsync(ChaveDoAnexo, new byte[] { 1 }, "application/pdf"));

        Assert.Same(falha, propagada);
    }

    private ArmazenamentoDosArquivosVerificados Criar() => new(_storage, Options.Create(new ArquivosVerificadosOptions
    {
        BucketDeEnvio = "envio",
        BucketDefinitivo = "definitivo",
    }));
}
