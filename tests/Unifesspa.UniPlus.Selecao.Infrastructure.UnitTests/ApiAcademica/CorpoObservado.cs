namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.ApiAcademica;

using System.Net;

/// <summary>Corpo de resposta que executa o que o teste pedir quando alguém o lê.</summary>
internal sealed class CorpoObservado(Func<CancellationToken, Task> aoLer) : HttpContent
{
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => aoLer(CancellationToken.None);

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken) =>
        aoLer(cancellationToken);

    protected override async Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken)
    {
        await aoLer(cancellationToken);
        return Stream.Null;
    }

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}
