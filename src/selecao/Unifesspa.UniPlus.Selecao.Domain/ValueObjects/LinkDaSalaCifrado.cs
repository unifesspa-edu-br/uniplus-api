namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O link de uma sala de videoconferência como fica gravado, com cifra individual.</summary>
public sealed class LinkDaSalaCifrado
{
    /// <summary>
    /// Comporta o maior link aceito: 2.048 caracteres ocupam até 6.144 bytes em UTF-8 e, com os 28 bytes da cifra, 8.232 em
    /// Base64. O restante é do prefixo com a versão da chave.
    /// </summary>
    public const int TamanhoMaximoEmBytes = 8300;
    private readonly byte[] _conteudo;

    private LinkDaSalaCifrado(byte[] conteudo) => _conteudo = (byte[])conteudo.Clone();

    public static LinkDaSalaCifrado Reidratar(byte[] conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        if (conteudo.Length is 0 or > TamanhoMaximoEmBytes)
        {
            throw new ArgumentException(paramName: nameof(conteudo), message: null);
        }

        return new(conteudo);
    }

    public byte[] ParaBytes() => (byte[])_conteudo.Clone();

    public override string ToString() => nameof(LinkDaSalaCifrado);
}
