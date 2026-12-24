namespace Unifesspa.UniPlus.Infrastructure.Core.Storage;

/// <summary>Monta a disposição de conteúdo para ver um arquivo no navegador.</summary>
public static class ContentDispositionParaVer
{
    /// <summary>
    /// Tipos que o navegador exibe sozinho: abrem na aba que o link abriu, em vez de virar download com a aba em branco. A lista é
    /// fechada: os demais (HTML, SVG e modelos editáveis, por exemplo) só servem baixados.
    /// </summary>
    internal static IReadOnlySet<string> TiposExibidosNoNavegador { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "image/jpeg",
        "image/png",
    };

    /// <summary><c>inline</c> quando o navegador exibe o tipo; qualquer outro tipo sai para baixar.</summary>
    public static string Com(string nomeDeApresentacao, string tipoDeMidia)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nomeDeApresentacao);
        ArgumentNullException.ThrowIfNull(tipoDeMidia);

        // filename* (RFC 5987): o nome percent-encoded não injeta parâmetros no cabeçalho.
        return TiposExibidosNoNavegador.Contains(tipoDeMidia)
            ? $"inline; filename*=UTF-8''{Uri.EscapeDataString(nomeDeApresentacao)}"
            : ContentDispositionParaBaixar.Com(nomeDeApresentacao);
    }
}
