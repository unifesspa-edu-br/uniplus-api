namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Globalization;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>Monta, desmonta e resolve os segmentos de um JSON Pointer (RFC 6901) no documento enviado; o escape de cada segmento é o do <see cref="PonteiroNoDocumento"/>.</summary>
public static class PonteiroJson
{
    public static string Acrescentar(string ponteiro, string segmento)
    {
        ArgumentNullException.ThrowIfNull(ponteiro);
        ArgumentNullException.ThrowIfNull(segmento);

        return $"{ponteiro}/{PonteiroNoDocumento.Escapado(segmento)}";
    }

    /// <summary>O valor que o ponteiro designa no documento, ou <see langword="null"/> quando o documento não o contém.</summary>
    public static JsonNode? Resolver(JsonNode documento, string ponteiro)
    {
        ArgumentNullException.ThrowIfNull(documento);

        return PonteiroNoDocumento.SegmentosDoPonteiro(ponteiro).Aggregate((JsonNode?)documento, Descer);
    }

    private static JsonNode? Descer(JsonNode? pai, string segmento) => pai switch
    {
        JsonObject objeto => objeto[segmento],
        JsonArray lista when int.TryParse(segmento, NumberStyles.None, CultureInfo.InvariantCulture, out int indice) && indice < lista.Count => lista[indice],
        _ => null,
    };
}
