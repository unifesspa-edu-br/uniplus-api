namespace Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;

internal static class DestinoDeLinkAceito
{
    public static bool Conferir(string? destino)
    {
        if (string.IsNullOrEmpty(destino) || destino.Any(char.IsWhiteSpace)
            || !Uri.TryCreate(destino, UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        return uri.Scheme.Equals("mailto", StringComparison.OrdinalIgnoreCase)
            || ((uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase)
                || uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase)) && !string.IsNullOrEmpty(uri.Host));
    }
}
