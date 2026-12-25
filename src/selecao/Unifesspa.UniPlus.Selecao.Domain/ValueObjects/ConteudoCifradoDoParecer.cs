namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O conteúdo cifrado do parecer ou da decisão sobre um documento dele. Não tem tamanho máximo: leva um texto de 2.000 caracteres e os
/// itens do edital, sem limite de quantidade, o que <see cref="TextoSensivelCifrado"/> não comporta.
/// </summary>
public sealed class ConteudoCifradoDoParecer
{
    private readonly byte[] _conteudo;

    private ConteudoCifradoDoParecer(byte[] conteudo) => _conteudo = (byte[])conteudo.Clone();

    public static ConteudoCifradoDoParecer Reidratar(byte[] conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        if (conteudo.Length == 0)
        {
            throw new ArgumentException("O conteúdo cifrado não pode ser vazio.", nameof(conteudo));
        }

        return new ConteudoCifradoDoParecer(conteudo);
    }

    public byte[] ParaBytes() => (byte[])_conteudo.Clone();

    public override string ToString() => nameof(ConteudoCifradoDoParecer);
}
