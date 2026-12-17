namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

/// <summary>Soma as leituras e os bytes que o fluxo do corpo da requisição entregou ao servidor.</summary>
internal sealed class ObservadorDoCorpoDaRequisicao
{
    private int _leituras;
    private long _bytes;

    public int LeiturasFeitas => Volatile.Read(ref _leituras);

    public long BytesEntregues => Interlocked.Read(ref _bytes);

    public void Registrar(int bytesEntregues)
    {
        Interlocked.Increment(ref _leituras);
        Interlocked.Add(ref _bytes, bytesEntregues);
    }
}

/// <summary>Põe o fluxo observado no lugar do corpo de cada requisição, antes de qualquer outra etapa do servidor.</summary>
internal sealed class FiltroDoCorpoObservado(ObservadorDoCorpoDaRequisicao observador) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        ArgumentNullException.ThrowIfNull(next);

        return app =>
        {
            app.Use(ObservarAsync);
            next(app);
        };
    }

    private Task ObservarAsync(HttpContext contexto, RequestDelegate proximo)
    {
        // O servidor real não dá tamanho ao corpo enviado em partes; o servidor de teste o calcula, e aqui se desfaz isso.
        if (contexto.Request.Headers.TransferEncoding.Contains("chunked", StringComparer.OrdinalIgnoreCase))
        {
            contexto.Request.ContentLength = null;
        }

        contexto.Request.Body = new FluxoObservado(contexto.Request.Body, observador);

        return proximo(contexto);
    }
}

/// <summary>Entrega os bytes do fluxo de origem e informa ao observador cada leitura feita.</summary>
internal sealed class FluxoObservado(Stream origem, ObservadorDoCorpoDaRequisicao observador) : Stream
{
    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        int entregues = await origem.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        observador.Registrar(entregues);

        return entregues;
    }

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        await ReadAsync(buffer.AsMemory(offset, count), cancellationToken).ConfigureAwait(false);

    public override int Read(byte[] buffer, int offset, int count)
    {
        int entregues = origem.Read(buffer, offset, count);
        observador.Registrar(entregues);

        return entregues;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

/// <summary>Um corpo que o cliente envia sem declarar o tamanho: a requisição chega sem <c>Content-Length</c>.</summary>
internal sealed class ConteudoSemTamanhoDeclarado(byte[] bytes) : HttpContent
{
    protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
    {
        ArgumentNullException.ThrowIfNull(stream);

        return stream.WriteAsync(bytes.AsMemory()).AsTask();
    }

    protected override bool TryComputeLength(out long length)
    {
        length = 0;

        return false;
    }
}
