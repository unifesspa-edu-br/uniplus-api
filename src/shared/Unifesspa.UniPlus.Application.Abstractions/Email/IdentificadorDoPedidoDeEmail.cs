namespace Unifesspa.UniPlus.Application.Abstractions.Email;

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// O identificador calculado de um pedido de e-mail: um UUID versão 8 com os 16 primeiros bytes do SHA-256 dos
/// componentes. Os mesmos componentes, na mesma ordem, dão sempre o mesmo identificador e, portanto, o mesmo
/// <c>Message-ID</c> no SMTP. Quando um componente identifica uma pessoa, o número é dado pessoal pseudonimizado: quem
/// conhece os demais componentes e um valor candidato o recalcula.
/// </summary>
public static class IdentificadorDoPedidoDeEmail
{
    private const int TamanhoDoGuid = 16;
    private const byte MascaraDaVersao = 0x0F;
    private const byte Versao8 = 0x80;
    private const byte MascaraDaVariante = 0x3F;
    private const byte VarianteRfc = 0x80;

    public static Guid De(params string[] componentes)
    {
        ArgumentNullException.ThrowIfNull(componentes);

        Span<byte> bytes = SHA256.HashData(Serializar(componentes)).AsSpan(0, TamanhoDoGuid);
        bytes[6] = (byte)((bytes[6] & MascaraDaVersao) | Versao8);
        bytes[8] = (byte)((bytes[8] & MascaraDaVariante) | VarianteRfc);

        return new Guid(bytes, bigEndian: true);
    }

    // Cada componente em UTF-8, precedido do comprimento em 4 bytes: um componente pode ser texto opaco e conter
    // qualquer separador, e a serialização não pode confundir dois conjuntos de componentes.
    private static byte[] Serializar(string[] componentes)
    {
        using MemoryStream saida = new();

        foreach (byte[] texto in componentes.Select(Encoding.UTF8.GetBytes))
        {
            EscreverComPrefixoDoComprimento(saida, texto);
        }

        return saida.ToArray();
    }

    private static void EscreverComPrefixoDoComprimento(MemoryStream saida, byte[] texto)
    {
        Span<byte> comprimento = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(comprimento, texto.Length);
        saida.Write(comprimento);
        saida.Write(texto);
    }
}
