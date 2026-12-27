namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using System.Net;

/// <summary>Corpo de resposta sem tamanho declarado, escrito conforme é lido.</summary>
internal sealed class CorpoSemTamanho(Func<Stream, CancellationToken, Task> escrever) : HttpContent
{
    private readonly TaskCompletionSource _leituraIniciada = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task LeituraIniciada => _leituraIniciada.Task;

    public static CorpoSemTamanho QueNuncaTermina() => new(async (destino, cancellationToken) =>
    {
        byte[] pedaco = [.. RedeSimulada.Pdf];

        while (true)
        {
            await destino.WriteAsync(pedaco, cancellationToken);
        }
    });

    public static CorpoSemTamanho QuePara() =>
        new((_, cancellationToken) => Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken));

    public static CorpoSemTamanho QueCai() => new((_, _) => throw new IOException("Conexão encerrada."));

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
        SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
    {
        _leituraIniciada.TrySetResult();
        return escrever(stream, cancellationToken);
    }

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}
