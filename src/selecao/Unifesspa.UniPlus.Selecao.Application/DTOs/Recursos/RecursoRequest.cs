namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.ComponentModel;
using System.Text.Json;

/// <summary>
/// O recurso completo, na apresentação e na alteração: a resposta e o aceite que não voltam na alteração saem da nova versão. As
/// decisões já contestadas têm de voltar todas.
/// </summary>
public sealed record RecursoRequest(
    [property: Description("As decisões contestadas; ao menos uma.")] IReadOnlyList<DecisaoContestadaDto>? Decisoes,
    [property: Description("As respostas do formulário do recurso, por código do campo.")] IReadOnlyDictionary<string, JsonElement>? Respostas,
    [property: Description("As ocorrências dos grupos que se repetem, por código do grupo.")]
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>? Grupos,
    [property: Description("Os termos aceitos no formulário do recurso.")] IReadOnlyList<AceiteDeTermoInput>? Aceites);
