namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Storage;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Storage;

public sealed class ArmazenamentoDosArquivosVerificadosTests
{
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

    private ArmazenamentoDosArquivosVerificados Criar() => new(_storage, Options.Create(new ArquivosVerificadosOptions
    {
        BucketDeEnvio = "envio",
        BucketDefinitivo = "definitivo",
    }));
}
