namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Text.Json;
using System.Text.Json.Nodes;

using Kernel.Results;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Normaliza o documento conforme o esquema: na importação, retira campos só de leitura e confere chaves;
/// na comparação, retira propriedades vazias ou iguais ao valor padrão e uniformiza instantes. Altera o documento recebido.
/// </summary>
public sealed class NormalizacaoDoDocumento(FormaDoNo forma)
{
    public IReadOnlyList<FieldError> Normalizar(JsonObject documento)
    {
        ArgumentNullException.ThrowIfNull(documento);

        RetiradaDosCamposSomenteLeitura.Retirar(NosDeclaradosNoEsquema.Listar(documento, forma));

        // O percurso refeito já não passa pelo que foi retirado, e é por ele que as chaves se conferem.
        return ConferenciaDasChaves.Repetidas(NosDeclaradosNoEsquema.Listar(documento, forma));
    }
    public void ParaComparar(JsonObject documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        IReadOnlyList<NoDoDocumento> nos = NosDeclaradosNoEsquema.Listar(documento, forma);
        RetiradaDosValoresPadrao.Retirar(nos);
        RetiradaDosVazios.Retirar(nos);
        IEnumerable<(JsonNode Valor, DateTimeOffset Instante)> instantes = nos
            .Where(static no => no.Forma.Instante && no.Valor is JsonValue)
            .Select(static no => (no.Valor, Instante: LerInstante((JsonValue)no.Valor)))
            .Where(static par => par.Instante is not null)
            .Select(static par => (par.Valor, par.Instante!.Value));
        foreach ((JsonNode valor, DateTimeOffset instante) in instantes.ToList())
        {
            valor.ReplaceWith(JsonValue.Create(HashCanonicalComputer.SerializeInstantCanonical(instante)));
        }
    }

    private static DateTimeOffset? LerInstante(JsonValue valor) =>
        valor.TryGetValue(out string? texto) && TentarLerInstante(texto, out DateTimeOffset instante) ? instante : null;

    private static bool TentarLerInstante(string? texto, out DateTimeOffset instante)
    {
        instante = default;
        return texto is not null && texto.Contains('T', StringComparison.Ordinal)
            && (texto.EndsWith('Z') || (texto.Length >= 6 && texto[^6] is '+' or '-'))
            && JsonSerializer.SerializeToElement(texto).TryGetDateTimeOffset(out instante);
    }
}
