namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Globalization;

/// <summary>
/// Leitura do instante escrito no documento. Exige o deslocamento explícito (<c>Z</c> ou <c>±hh:mm</c>) e o preserva: se o
/// instante está em UTC, quem decide é o domínio. Texto inválido ou sem deslocamento fica ausente.
/// </summary>
internal static class LeituraDaDataDeLiberacao
{
    internal static DateTimeOffset? Ler(string? texto) =>
        texto is not null && TemDeslocamentoExplicito(texto)
        && DateTimeOffset.TryParseExact(texto, "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset data)
            ? data
            : null;

    private static bool TemDeslocamentoExplicito(string texto) =>
        texto.EndsWith('Z') || (texto.Length > 6 && texto[^6] is '+' or '-' && texto[^3] == ':');
}
