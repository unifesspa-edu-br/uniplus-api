namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que quem avalia registra na conferência de um cadastro, cifrado num só conteúdo, porque cada cifra é uma chamada ao serviço de chaves.
/// O teto é maior que o das marcações do parecer porque cada marcação leva o instante e o envio que a sustentam, e o mesmo conteúdo
/// recebe os textos que quem avalia ainda não entregou.
/// </summary>
public sealed class ConteudoCifradoDaConferencia
{
    public const int TamanhoMaximoEmBytes = 655_360;
    private readonly byte[] _conteudo;

    private ConteudoCifradoDaConferencia(byte[] conteudo) => _conteudo = (byte[])conteudo.Clone();

    public static ConteudoCifradoDaConferencia Reidratar(byte[] conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        if (conteudo.Length is 0 or > TamanhoMaximoEmBytes)
        {
            throw new ArgumentException($"O conteúdo cifrado deve ter de 1 a {TamanhoMaximoEmBytes} bytes.", nameof(conteudo));
        }

        return new ConteudoCifradoDaConferencia(conteudo);
    }

    public byte[] ParaBytes() => (byte[])_conteudo.Clone();

    public override string ToString() => nameof(ConteudoCifradoDaConferencia);
}
