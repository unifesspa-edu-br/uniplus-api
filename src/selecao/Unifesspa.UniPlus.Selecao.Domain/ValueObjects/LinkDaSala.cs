namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Text;

/// <summary>
/// O link de uma sala de videoconferência, em claro. Quem tem o link entra na sala: só existe na memória, enquanto a
/// resposta é montada, e o texto dele nunca sai por <see cref="ToString"/>.
/// </summary>
public sealed class LinkDaSala
{
    public const int TamanhoMaximoEmCaracteres = EnderecoDeVideoconferencia.ComprimentoMaximo;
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

    public override string ToString() => nameof(LinkDaSala);
}
