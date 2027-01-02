namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Buffers.Binary;
using System.Text;

/// <summary>
/// Um pacote em memória que pede para parar quando metade de uma das partes foi lida pela enésima vez, e diz até onde a
/// leitura dela seguiu.
/// </summary>
internal sealed class ArquivoQueCancelaNaLeitura : MemoryStream
{
    private const int TamanhoDoCabecalho = 30;
    private const int TamanhoComprimidoNoCabecalho = 18;

    private readonly CancellationTokenSource _cancelamento = new();
    private readonly int _inicioDaParte;
    private readonly int _tamanhoDaParte;
    private readonly int _leituraQueCancela;
    private int _leituras;

    public ArquivoQueCancelaNaLeitura(byte[] pacote, string parte, int leitura)
        : base(pacote)
    {
        // O nome vem logo depois do cabeçalho da parte, e o conteúdo, logo depois do nome.
        int nome = pacote.AsSpan().IndexOf(Encoding.ASCII.GetBytes(parte));
        ReadOnlySpan<byte> cabecalho = pacote.AsSpan(nome - TamanhoDoCabecalho, TamanhoDoCabecalho);
        _tamanhoDaParte = BinaryPrimitives.ReadInt32LittleEndian(cabecalho[TamanhoComprimidoNoCabecalho..]);
        _inicioDaParte = nome + parte.Length;
        _leituraQueCancela = leitura;
    }

    public CancellationToken Cancelamento => _cancelamento.Token;

    /// <summary>Quanto da parte, de 0 a 1, foi lido na leitura em que veio o pedido de parar.</summary>
    public double FracaoLida { get; private set; }

    // Toda leitura passa por aqui: numa classe derivada, o MemoryStream encaminha para este método as outras formas de ler.
    public override int Read(byte[] buffer, int offset, int count)
    {
        int posicao = (int)Position - _inicioDaParte;
        int lidos = base.Read(buffer, offset, count);
        Acompanhar(posicao, lidos);

        return lidos;
    }

    protected override void Dispose(bool disposing)
    {
        _cancelamento.Dispose();
        base.Dispose(disposing);
    }

    private void Acompanhar(int posicao, int lidos)
    {
        _leituras += posicao == 0 ? 1 : 0;
        if (_leituras != _leituraQueCancela || posicao < 0 || posicao >= _tamanhoDaParte)
        {
            return;
        }

        FracaoLida = Math.Max(FracaoLida, (double)(posicao + lidos) / _tamanhoDaParte);
        if (FracaoLida >= 0.5)
        {
            _cancelamento.Cancel();
        }
    }
}
