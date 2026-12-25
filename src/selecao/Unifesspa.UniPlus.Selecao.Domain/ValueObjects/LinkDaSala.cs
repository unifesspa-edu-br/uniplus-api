namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Text;

/// <summary>
/// O link de uma sala de videoconferência, em claro. Quem tem o link entra na sala: só existe na memória, enquanto a
/// resposta é montada, e o texto dele nunca sai por <see cref="ToString"/>.
/// </summary>
public sealed class LinkDaSala
{
    public const int TamanhoMaximoEmCaracteres = EnderecoDeVideoconferencia.ComprimentoMaximo;
    private const string ServidorDoGoogleMeet = "meet.google.com";
    private readonly string _endereco;

    private LinkDaSala(string endereco) => _endereco = endereco;

    /// <summary>Lê o link informado; nulo quando não é <c>https</c>, não tem servidor, traz credencial ou passa do tamanho.</summary>
    public static LinkDaSala? Ler(string? texto) => EnderecoDeVideoconferencia.Normalizar(texto) is { } endereco ? new(endereco) : null;

    /// <summary>Recompõe o link a partir do conteúdo já decifrado.</summary>
    /// <exception cref="ArgumentException">O conteúdo não é um link aceito.</exception>
    public static LinkDaSala DeBytes(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        return Ler(Encoding.UTF8.GetString(bytes)) ?? throw new ArgumentException(paramName: nameof(bytes), message: null);
    }

    public byte[] ParaBytes() => Encoding.UTF8.GetBytes(_endereco);

    public string ParaTexto() => _endereco;

    /// <summary>Se é o mesmo endereço, caractere a caractere, já sem os espaços e com o servidor em minúsculas.</summary>
    public bool IgualA(LinkDaSala? outro) => outro is not null && string.Equals(_endereco, outro._endereco, StringComparison.Ordinal);

    /// <summary>
    /// Se os dois links levam à mesma sala, sem contar o que vem depois de <c>#</c> nem a barra no fim. No Google Meet a sala é o
    /// caminho, sem diferença de maiúsculas, e os parâmetros são só da entrada. Nos demais servidores os parâmetros podem identificar
    /// a sala: ela só é a mesma quando servidor, porta, caminho e parâmetros são iguais.
    /// </summary>
    public bool LevaAMesmaSalaQue(LinkDaSala outro)
    {
        ArgumentNullException.ThrowIfNull(outro);
        Uri este = new(_endereco);
        Uri aquele = new(outro._endereco);
        if (!string.Equals(este.Host, aquele.Host, StringComparison.Ordinal))
        {
            return false;
        }

        return string.Equals(este.Host, ServidorDoGoogleMeet, StringComparison.Ordinal)
            ? string.Equals(Caminho(este), Caminho(aquele), StringComparison.OrdinalIgnoreCase)
            : este.Port == aquele.Port && string.Equals(Caminho(este) + este.Query, Caminho(aquele) + aquele.Query, StringComparison.Ordinal);
    }

    public override string ToString() => nameof(LinkDaSala);

    private static string Caminho(Uri endereco) => endereco.AbsolutePath.TrimEnd('/');
}
