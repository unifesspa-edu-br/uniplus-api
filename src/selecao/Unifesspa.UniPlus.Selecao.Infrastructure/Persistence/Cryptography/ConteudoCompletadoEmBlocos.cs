namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

using System.Buffers.Binary;

/// <summary>
/// A forma em claro do que é cifrado: o tamanho do cabeçalho em 4 bytes, do mais para o menos significativo, o cabeçalho em JSON, o texto
/// em UTF-8 e zeros até completar o último bloco. O tamanho do conteúdo cifrado só diz quantos blocos há, e não o tamanho do texto.
/// </summary>
internal sealed record ConteudoCompletadoEmBlocos(byte[] Cabecalho, byte[] Texto)
{
    private const int BytesDoTamanho = sizeof(int);

    internal byte[] ParaBytes(int tamanhoDoBloco)
    {
        // O fim do texto é o primeiro zero do preenchimento.
        if (Texto.Contains((byte)0))
        {
            throw new InvalidOperationException("O texto a cifrar não pode ter o caractere nulo.");
        }

        int ocupado = BytesDoTamanho + Cabecalho.Length + Texto.Length;
        byte[] conteudo = new byte[(ocupado + tamanhoDoBloco - 1) / tamanhoDoBloco * tamanhoDoBloco];
        BinaryPrimitives.WriteInt32BigEndian(conteudo, Cabecalho.Length);
        Cabecalho.CopyTo(conteudo, BytesDoTamanho);
        Texto.CopyTo(conteudo, BytesDoTamanho + Cabecalho.Length);
        return conteudo;
    }

    /// <exception cref="FormatException">O conteúdo não tem esta forma.</exception>
    internal static ConteudoCompletadoEmBlocos DeBytes(byte[] conteudo)
    {
        if (!BinaryPrimitives.TryReadInt32BigEndian(conteudo, out int tamanho) || tamanho < 0 || tamanho > conteudo.Length - BytesDoTamanho)
        {
            throw new FormatException("O tamanho do cabeçalho não confere.");
        }

        ReadOnlySpan<byte> depoisDoTamanho = conteudo.AsSpan(BytesDoTamanho);
        return new(depoisDoTamanho[..tamanho].ToArray(), depoisDoTamanho[tamanho..].TrimEnd((byte)0).ToArray());
    }
}
