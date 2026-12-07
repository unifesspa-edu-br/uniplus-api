namespace Unifesspa.UniPlus.Infrastructure.Core.Storage;

/// <summary>Monta a disposição de conteúdo para baixar um arquivo.</summary>
public static class ContentDispositionParaBaixar
{
    public static string Com(string nomeDeApresentacao)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nomeDeApresentacao);

        // filename* (RFC 5987): o nome percent-encoded não injeta parâmetros no cabeçalho.
        return $"attachment; filename*=UTF-8''{Uri.EscapeDataString(nomeDeApresentacao)}";
    }
}
