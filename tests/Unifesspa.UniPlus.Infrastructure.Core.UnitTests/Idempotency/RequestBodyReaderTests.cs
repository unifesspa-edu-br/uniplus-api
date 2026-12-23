namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Idempotency;

using System.Text;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;

using Unifesspa.UniPlus.Infrastructure.Core.CorpoDaRequisicao;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

public sealed class RequestBodyReaderTests
{
    [Fact(DisplayName = "O corpo lido volta ao início para o model binder consumi-lo")]
    public async Task CorpoLido_VoltaAoInicio()
    {
        DefaultHttpContext http = new();
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("{\"a\":1}"));

        byte[] lido = await RequestBodyReader.ReadWithoutConsumingAsync(http.Request, CancellationToken.None);

        Encoding.UTF8.GetString(lido).Should().Be("{\"a\":1}");
        http.Request.Body.Position.Should().Be(0);
    }

    [Fact(DisplayName = "O corpo com comprimento declarado zero é lido como vazio")]
    public async Task ComprimentoZero_LeVazio()
    {
        DefaultHttpContext http = new();
        http.Request.ContentLength = 0;

        byte[] lido = await RequestBodyReader.ReadWithoutConsumingAsync(http.Request, CancellationToken.None);

        lido.Should().BeEmpty();
    }

    [Fact(DisplayName = "A exceção 413 que o servidor lança ao ler além do limite sobe sem ser traduzida")]
    public async Task LeituraAlemDoLimite_PropagaAExcecao()
    {
        DefaultHttpContext http = new();
        http.Request.Body = new CorpoQueEstouraOLimite();

        Func<Task> ler = () => RequestBodyReader.ReadWithoutConsumingAsync(http.Request, CancellationToken.None);

        (await ler.Should().ThrowAsync<BadHttpRequestException>()).Which.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
    }

    [Theory(DisplayName = "O corpo aceito fica em memória, inclusive no tamanho máximo do limite em vigor")]
    [InlineData(true, (int)LimiteDoCorpoDaRequisicaoOptions.PadraoEmBytes, (int)LimiteDoCorpoDaRequisicaoOptions.PadraoEmBytes)]
    [InlineData(true, 10 * 1024 * 1024, 10 * 1024 * 1024)]
    [InlineData(true, 16 * 1024, 16 * 1024)]
    [InlineData(true, null, 3 * 1024 * 1024)]
    [InlineData(false, null, 3 * 1024 * 1024)]
    public async Task CorpoAceito_FicaEmMemoria(bool servidorInforma, int? limiteDoServidor, int tamanho)
    {
        DefaultHttpContext http = new();
        if (servidorInforma)
        {
            http.Features.Set<IHttpMaxRequestBodySizeFeature>(new LimiteDoServidor(limiteDoServidor));
        }

        http.Request.Body = new CorpoDaRede(new byte[tamanho]);

        byte[] lido = await RequestBodyReader.ReadWithoutConsumingAsync(http.Request, CancellationToken.None);

        lido.Should().HaveCount(tamanho);
        await using FileBufferingReadStream guardado = http.Request.Body.Should().BeOfType<FileBufferingReadStream>().Subject;
        guardado.InMemory.Should().BeTrue();
    }

    private sealed class LimiteDoServidor(long? limite) : IHttpMaxRequestBodySizeFeature
    {
        public bool IsReadOnly => true;

        public long? MaxRequestBodySize { get; set; } = limite;
    }

    // O corpo que chega pela rede não se relê: é o que leva o ASP.NET Core a guardá-lo para a segunda leitura.
    private sealed class CorpoDaRede(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }

    private sealed class CorpoQueEstouraOLimite : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge);
    }
}
