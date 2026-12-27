namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Storage;

using System.Net;
using System.Net.Http.Headers;
using System.Text;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Minio;
using Minio.Exceptions;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Storage;

public sealed class MinioStorageServiceGravacaoTests : IDisposable
{
    private readonly ServidorDeArmazenamentoDeTeste _servidor = new();
    private readonly HttpClient _http;
    private readonly IMinioClient _cliente;

    public MinioStorageServiceGravacaoTests()
    {
        _http = new HttpClient(_servidor, disposeHandler: false);
        _cliente = new MinioClient().WithEndpoint("armazenamento.teste:9000")
            .WithCredentials("acesso-de-teste", "segredo-de-teste").WithRegion("us-east-1").WithHttpClient(_http).Build();
    }

    [Fact]
    public async Task GravarAsync_EnviaConteudoTamanhoETipoDeMidia()
    {
        byte[] origem = Encoding.ASCII.GetBytes("antes%PDF-1.7depois");
        ReadOnlyMemory<byte> conteudo = origem.AsMemory(5, 8);

        await Criar().GravarAsync("definitivo", "pasta/confirmado.pdf", conteudo, "application/pdf");

        _servidor.Envios.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new EnvioRecebido("PUT", "/definitivo/pasta/confirmado.pdf", "application/pdf", 8, "%PDF-1.7"));
    }

    [Fact]
    public async Task GravarAsync_RecusaDoArmazenamento_PropagaAExcecaoSemOConteudo()
    {
        _servidor.Resposta = HttpStatusCode.Forbidden;

        Func<Task> gravar = () => Criar().GravarAsync("definitivo", "pasta/confirmado.pdf", "conteudo-do-arquivo"u8.ToArray(), "application/pdf");

        (await gravar.Should().ThrowAsync<MinioException>()).Which.ToString().Should().NotContain("conteudo-do-arquivo");
    }

    [Fact]
    public async Task GravarAsync_SemTipoDeMidia_LancaSemEnviar()
    {
        Func<Task> gravar = () => Criar().GravarAsync("definitivo", "pasta/confirmado.pdf", new byte[] { 1 }, " ");

        await gravar.Should().ThrowAsync<ArgumentException>();
        _servidor.Envios.Should().BeEmpty();
    }

    public void Dispose()
    {
        _cliente.Dispose();
        _http.Dispose();
        _servidor.Dispose();
    }

    private MinioStorageService Criar() => new(
        _cliente, _cliente, Substitute.For<IHttpClientFactory>(), Options.Create(new StorageOptions()), TimeProvider.System);

    private sealed record EnvioRecebido(string Metodo, string Caminho, string? TipoDeMidia, long? Tamanho, string Conteudo);

    private sealed class ServidorDeArmazenamentoDeTeste : HttpMessageHandler
    {
        private const string Recusa = "<Error><Code>AccessDenied</Code><Message>Access Denied.</Message></Error>";

        public List<EnvioRecebido> Envios { get; } = [];

        public HttpStatusCode Resposta { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Envios.Add(await LerAsync(request, cancellationToken));
            HttpResponseMessage resposta = new(Resposta) { RequestMessage = request };
            resposta.Headers.ETag = new EntityTagHeaderValue("\"etag-de-teste\"");
            if (Resposta != HttpStatusCode.OK) resposta.Content = new StringContent(Recusa, Encoding.UTF8, "application/xml");
            return resposta;
        }

        private static async Task<EnvioRecebido> LerAsync(HttpRequestMessage request, CancellationToken cancellationToken) => new(
            request.Method.Method,
            request.RequestUri!.AbsolutePath,
            request.Content!.Headers.ContentType?.MediaType,
            request.Content.Headers.ContentLength,
            Encoding.ASCII.GetString(await request.Content.ReadAsByteArrayAsync(cancellationToken)));
    }
}
