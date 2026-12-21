namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Text;

public sealed class TextoSensivel
{
    public const int TamanhoMaximoEmCaracteres = 500;
    private readonly string _texto;

    private TextoSensivel(string texto) => _texto = texto;

    public static TextoSensivel Criar(string? texto)
    {
        string? aparado = texto?.Trim();
        if (!EhValido(texto))
        {
            throw new ArgumentException(paramName: nameof(texto), message: null);
        }
        return new TextoSensivel(aparado!);
    }

    public static bool EhValido(string? texto)
    {
        string? aparado = texto?.Trim();
        return !string.IsNullOrEmpty(aparado) && aparado.Length <= TamanhoMaximoEmCaracteres && !aparado.Contains('\0');
    }

    public static TextoSensivel DeBytes(byte[] bytes) => Criar(Encoding.UTF8.GetString(bytes));

    public bool MesmoTexto(TextoSensivel outro)
    {
        ArgumentNullException.ThrowIfNull(outro);
        return string.Equals(_texto, outro._texto, StringComparison.Ordinal);
    }

    public byte[] ParaBytes() => Encoding.UTF8.GetBytes(_texto);

    public string ParaTexto() => _texto;

    public override string ToString() => nameof(TextoSensivel);
}
