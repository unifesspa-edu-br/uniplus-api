namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As respostas de uma lista de conferência inteira, cifradas num só conteúdo, porque cada cifra é uma chamada ao serviço de chaves.
/// </summary>
public sealed class ConteudoCifradoDasMarcacoes
{
    public const int TamanhoMaximoEmBytes = 65_536;

    /// <summary>
    /// Quantas respostas, com as maiores chaves, comprovadamente cabem. Passa do limite de itens de uma banca, para que a lista publicada
    /// antes dele continue aceitando parecer.
    /// </summary>
    public const int MaximoDeRespostas = 500;
    private readonly byte[] _conteudo;

    private ConteudoCifradoDasMarcacoes(byte[] conteudo) => _conteudo = (byte[])conteudo.Clone();

    public static ConteudoCifradoDasMarcacoes Reidratar(byte[] conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        if (conteudo.Length is 0 or > TamanhoMaximoEmBytes)
        {
            throw new ArgumentException($"O conteúdo cifrado deve ter de 1 a {TamanhoMaximoEmBytes} bytes.", nameof(conteudo));
        }

        return new ConteudoCifradoDasMarcacoes(conteudo);
    }

    public byte[] ParaBytes() => (byte[])_conteudo.Clone();

    public override string ToString() => nameof(ConteudoCifradoDasMarcacoes);
}
