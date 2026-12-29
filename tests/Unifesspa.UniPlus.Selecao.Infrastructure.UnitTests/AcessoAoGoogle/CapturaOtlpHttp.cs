namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using System.Collections.Concurrent;
using System.Net;

internal sealed class CapturaOtlpHttp
{
    private readonly ConcurrentQueue<byte[]> _corposDeRastro = new();

    public IReadOnlyList<byte[]> CorposDeRastro => _corposDeRastro.ToArray();

    public HttpClient CriarCliente() => new(new Transporte(this));

    private sealed class Transporte(CapturaOtlpHttp captura) : HttpMessageHandler
    {
        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (EhExportacaoDeRastros(request))
            {
                using Stream conteudo = request.Content!.ReadAsStream(cancellationToken);
                using MemoryStream corpo = new();
                conteudo.CopyTo(corpo);
                captura._corposDeRastro.Enqueue(corpo.ToArray());
            }

            return new HttpResponseMessage(HttpStatusCode.OK);
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (EhExportacaoDeRastros(request))
            {
                byte[] corpo = await request.Content!.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                captura._corposDeRastro.Enqueue(corpo);
            }

            return new HttpResponseMessage(HttpStatusCode.OK);
        }

        private static bool EhExportacaoDeRastros(HttpRequestMessage request) =>
            string.Equals(request.RequestUri?.AbsolutePath, "/v1/traces", StringComparison.Ordinal)
            && string.Equals(request.Content?.Headers.ContentType?.MediaType, "application/x-protobuf", StringComparison.Ordinal);
    }
}
