namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

using System.Net;
using System.Text;

/// <summary>Corpo que só pode ser lido uma vez, como o que vem de um fluxo de dados.</summary>
internal sealed class CorpoDeLeituraUnica(string texto) : HttpContent
{
    private bool _lido;

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        if (_lido)
        {
            throw new InvalidOperationException("O corpo já foi lido.");
        }

        _lido = true;
        await stream.WriteAsync(Encoding.UTF8.GetBytes(texto));
    }

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}
