namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

/// <summary>Regra do endereço de um serviço que recebe credencial ou dado pessoal.</summary>
public static class EnderecoDeServico
{
    /// <summary>Aceita URL absoluta https; http só em máquina local (localhost, 127.0.0.1 ou ::1).</summary>
    public static bool EhSeguro(string? endereco) =>
        Uri.TryCreate(endereco, UriKind.Absolute, out Uri? uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && EhMaquinaLocal(uri)));

    private static bool EhMaquinaLocal(Uri uri) =>
        string.Equals(uri.DnsSafeHost, "localhost", StringComparison.OrdinalIgnoreCase)
        || uri.DnsSafeHost is "127.0.0.1" or "::1";
}
