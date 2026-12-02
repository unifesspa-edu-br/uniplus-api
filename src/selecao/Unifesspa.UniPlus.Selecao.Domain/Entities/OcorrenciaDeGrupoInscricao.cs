namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>Uma ocorrência de grupo repetível da inscrição, pelo id estável do membro.</summary>
public sealed record OcorrenciaDeGrupoInscricao(string Id, IReadOnlyDictionary<string, JsonElement> Respostas)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyDictionary<string, RespostaCalculadaComData> Calculadas { get; init; } = System.Collections.Frozen.FrozenDictionary<string, RespostaCalculadaComData>.Empty;
    internal bool MesmosCalculos(OcorrenciaDeGrupoInscricao outra) =>
        Calculadas.Count == outra.Calculadas.Count && Calculadas.All(par => outra.Calculadas.TryGetValue(par.Key, out RespostaCalculadaComData? calculada)
            && par.Value.Referencia == calculada.Referencia && JsonElement.DeepEquals(par.Value.Resposta, calculada.Resposta));
}
