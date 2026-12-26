namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A única regra do endereço de acesso a uma videoconferência, tanto do declarado na configuração da banca quanto do link de cada
/// sessão: <c>https</c>, com servidor, sem usuário nem senha e dentro do tamanho.
/// </summary>
internal static class EnderecoDeVideoconferencia
{
    internal const int ComprimentoMaximo = 2048;

    /// <summary>O endereço sem espaços nas pontas e com o servidor em minúsculas; nulo quando não é aceito.</summary>
    internal static string? Normalizar(string? endereco)
    {
        string? texto = endereco?.Trim();
        if (texto is null || !Uri.TryCreate(texto, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps
            || string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return null;
        }

        int fim = texto.IndexOfAny(['/', '?', '#'], texto.IndexOf("://", StringComparison.Ordinal) + 3);
        string normalizado = uri.GetLeftPart(UriPartial.Authority) + (fim < 0 ? "" : texto[fim..]);
        return normalizado.Length <= ComprimentoMaximo ? normalizado : null;
    }
}
