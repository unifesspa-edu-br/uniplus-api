namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O conteúdo cifrado do parecer ou da decisão sobre um documento dele. Comporta um texto de 2.000 caracteres, o que
/// <see cref="TextoSensivelCifrado"/> não comporta.
/// </summary>
public sealed class ConteudoCifradoDoParecer
{
    public const int TamanhoMaximoEmBytes = 16_384;
    private readonly byte[] _conteudo;

    private ConteudoCifradoDoParecer(byte[] conteudo) => _conteudo = (byte[])conteudo.Clone();

    public static ConteudoCifradoDoParecer Reidratar(byte[] conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        if (conteudo.Length is 0 or > TamanhoMaximoEmBytes)
        {
            throw new ArgumentException($"O conteúdo cifrado deve ter de 1 a {TamanhoMaximoEmBytes} bytes.", nameof(conteudo));
        }

        return new ConteudoCifradoDoParecer(conteudo);
    }

    public byte[] ParaBytes() => (byte[])_conteudo.Clone();

    public override string ToString() => nameof(ConteudoCifradoDoParecer);
}
