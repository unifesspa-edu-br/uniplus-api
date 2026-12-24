namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TextoSensivelCifrado
{
    /// <summary>Comporta o maior texto aceito, de 2.000 caracteres de 3 bytes, depois de cifrado. Cada coluna tem o próprio limite.</summary>
    public const int TamanhoMaximoEmBytes = 10_800;

    private readonly byte[] _conteudo;

    private TextoSensivelCifrado(byte[] conteudo) => _conteudo = (byte[])conteudo.Clone();

    public static TextoSensivelCifrado Reidratar(byte[] conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        if (conteudo.Length == 0 || conteudo.Length > TamanhoMaximoEmBytes)
        {
            throw new ArgumentException(paramName: nameof(conteudo), message: null);
        }
        return new TextoSensivelCifrado(conteudo);
    }

    public byte[] ParaBytes() => (byte[])_conteudo.Clone();

    public override string ToString() => nameof(TextoSensivelCifrado);
}
