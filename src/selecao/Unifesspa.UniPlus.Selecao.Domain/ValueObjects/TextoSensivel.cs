namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Text;

public sealed class TextoSensivel
{
    /// <summary>O limite de quem não informa outro.</summary>
    public const int TamanhoMaximoEmCaracteres = 500;

    private readonly string _texto;

    private TextoSensivel(string texto) => _texto = texto;

    public static TextoSensivel Criar(string? texto, int limiteEmCaracteres = TamanhoMaximoEmCaracteres)
    {
        string? aparado = texto?.Trim();
        if (!EhValido(texto, limiteEmCaracteres))
        {
            throw new ArgumentException(paramName: nameof(texto), message: null);
        }
        return new TextoSensivel(aparado!);
    }

    public static bool EhValido(string? texto, int limiteEmCaracteres = TamanhoMaximoEmCaracteres)
    {
        string? aparado = texto?.Trim();
        return !string.IsNullOrEmpty(aparado) && aparado.Length <= limiteEmCaracteres && !aparado.Contains('\0');
    }

    /// <summary>Reconstrói o texto já gravado. O limite se confere só ao criar, porque cada uso tem o seu.</summary>
    public static TextoSensivel DeBytes(byte[] bytes) => Criar(Encoding.UTF8.GetString(bytes), int.MaxValue);

    public bool MesmoTexto(TextoSensivel outro)
    {
        ArgumentNullException.ThrowIfNull(outro);
        return string.Equals(_texto, outro._texto, StringComparison.Ordinal);
    }

    public byte[] ParaBytes() => Encoding.UTF8.GetBytes(_texto);

    public string ParaTexto() => _texto;

    public override string ToString() => nameof(TextoSensivel);
}
