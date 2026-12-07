namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.Armazenamento;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Autorizacao.Infrastructure.ExternalServices;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;

public sealed class ArmazenamentoDosDocumentosDaAutorizacaoTests
{
    [Theory]
    [InlineData("Declaração \"final\"; v2.pdf", "attachment; filename*=UTF-8''Declara%C3%A7%C3%A3o%20%22final%22%3B%20v2.pdf")]
    [InlineData("Arquivo 1.pdf", "attachment; filename*=UTF-8''Arquivo%201.pdf")]
    public async Task GerarUrlDeLeituraAsync_NomeDeArquivo_EncaminhaDisposicaoCodificada(string nome, string disposicao)
    {
        IStorageService storage = Substitute.For<IStorageService>();
        ArmazenamentoDosDocumentosDaAutorizacao armazenamento = new(
            storage, Options.Create(new ArquivosDaAutorizacaoOptions { BucketDefinitivo = "documentos-definitivos" }));
        TimeSpan expiracao = TimeSpan.FromMinutes(5);
        using CancellationTokenSource cancelamento = new();

        await armazenamento.GerarUrlDeLeituraAsync("chave-do-documento", nome, expiracao, cancelamento.Token);

        await storage.Received(1).GerarUrlTemporariaComDisposicaoAsync(
            "documentos-definitivos", "chave-do-documento", expiracao, disposicao, cancelamento.Token);
    }
}
