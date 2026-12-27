namespace Unifesspa.UniPlus.ArquivosEnviados;

/// <summary>
/// O caminho, no armazenamento definitivo, dos anexos do resultado que o próprio sistema gera.
/// </summary>
public static class CaminhoDosAnexosDoResultado
{
    public const string Prefixo = "selecao/anexos-do-resultado/";

    /// <summary>Confere se a chave aponta para um objeto dentro do caminho.</summary>
    /// <exception cref="ArgumentException">
    /// A chave está em branco, fora do caminho (inclusive com barra inicial), é o próprio caminho ou contém <c>..</c>.
    /// </exception>
    public static void Conferir(string chave)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chave);
        if (!chave.StartsWith(Prefixo, StringComparison.Ordinal)
            || chave.Length == Prefixo.Length
            || chave.Contains("..", StringComparison.Ordinal))
            throw new ArgumentException("A chave não aponta para um anexo do resultado.", nameof(chave));
    }
}
