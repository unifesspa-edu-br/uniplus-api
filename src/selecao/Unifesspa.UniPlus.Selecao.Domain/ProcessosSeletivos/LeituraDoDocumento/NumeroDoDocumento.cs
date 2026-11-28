namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O número que o documento traz como texto, convertido sem perder nada: o decimal só vale quando o texto e o valor convertido são o
/// mesmo número, dígito por dígito, porque a conversão do .NET arredonda o que passa da precisão do decimal; o inteiro só vale quando
/// cabe em 32 bits. Texto ausente é sem número, e o ilegível ou o que perderia dígito não é convertido.
/// </summary>
internal static class NumeroDoDocumento
{
    /// <summary>Converte o texto em decimal; falso quando ele não é número, não cabe ou perderia dígitos significativos.</summary>
    internal static bool TentarDecimal(string texto, out decimal valor) =>
        decimal.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out valor)
        && MesmoNumero(texto, valor.ToString(CultureInfo.InvariantCulture));

    /// <summary>Converte o texto em inteiro de 32 bits; falso quando ele não é número inteiro ou estoura o limite.</summary>
    internal static bool TentarInteiro(string texto, out int valor) =>
        int.TryParse(texto, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out valor);

    /// <summary>O inteiro do texto do campo: ausente é sem valor, e o presente ilegível é recusado no campo com a recusa dada, sem repetir o texto.</summary>
    internal static InteiroLido Inteiro(string? texto, string campo, DomainError recusa) =>
        texto is null ? new(null, null, false)
        : TentarInteiro(texto, out int valor) ? new(valor, null, false)
        : new(null, new FieldError(campo, recusa), true);

    // Os dois textos são o mesmo número quando têm o mesmo sinal, os mesmos dígitos significativos e a mesma potência de dez.
    private static bool MesmoNumero(string a, string b) => Normalizado(a) == Normalizado(b);

    private static (bool Negativo, string Digitos, int Expoente) Normalizado(string texto)
    {
        string limpo = texto.Trim();
        bool negativo = limpo.StartsWith('-');
        string semSinal = limpo.TrimStart('+', '-');
        int posicaoDoExpoente = semSinal.IndexOfAny(['e', 'E']);
        int expoente = posicaoDoExpoente < 0 ? 0 : int.Parse(semSinal[(posicaoDoExpoente + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        string mantissa = posicaoDoExpoente < 0 ? semSinal : semSinal[..posicaoDoExpoente];
        int ponto = mantissa.IndexOf('.', StringComparison.Ordinal);
        string digitos = mantissa.Replace(".", string.Empty, StringComparison.Ordinal).TrimStart('0');
        int escala = ponto < 0 ? 0 : mantissa.Length - ponto - 1;
        string semZerosAFrente = digitos.TrimEnd('0');

        return digitos.Length == 0
            ? (false, string.Empty, 0)
            : (negativo, semZerosAFrente, expoente - escala + (digitos.Length - semZerosAFrente.Length));
    }
}

/// <summary>
/// O inteiro que o documento trouxe como texto: o valor quando coube, a recusa quando o texto presente não é inteiro de 32 bits.
/// A conferência da forma usa o substituto no lugar do ilegível, para não somar a causa de campo obrigatório à da leitura.
/// </summary>
internal readonly record struct InteiroLido(int? Valor, FieldError? Recusa, bool Ilegivel)
{
    internal int? ParaConferir(int substituto) => Valor ?? (Ilegivel ? substituto : null);

    internal IEnumerable<FieldError> Recusas => Recusa is null ? [] : [Recusa];
}
