namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using System.Globalization;

/// <summary>Leitura do instante UTC declarado no documento.</summary>
public static class LeituraDaDataDeLiberacao
{
    public static DateTimeOffset? Ler(string? texto)
    {
        if (texto is null || !(texto.EndsWith('Z') || texto.EndsWith("+00:00", StringComparison.Ordinal)))
            return null;
        return DateTimeOffset.TryParseExact(texto, "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out DateTimeOffset data) ? data : null;
    }
}
