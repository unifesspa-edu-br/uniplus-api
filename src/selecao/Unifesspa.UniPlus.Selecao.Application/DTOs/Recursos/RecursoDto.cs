namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>A última versão do recurso, com as listas na forma do pedido, para a pessoa alterar a partir dela.</summary>
public sealed record RecursoDto(
    Guid PrazoDeRecursoId,
    int Versao,
    DateTimeOffset ApresentadaEm,
    bool PodeAlterar,
    IReadOnlyList<DecisaoContestadaDto> Decisoes,
    IReadOnlyDictionary<string, JsonElement> Respostas,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> Grupos,
    IReadOnlyList<AceiteDeTermoInput> Aceites,
    [property: Description("Todos os arquivos enviados no recurso, os do formulário e os de documento não aceito, inclusive os que ainda não constam da última versão. Não voltam no pedido de alteração: o sistema inclui na versão nova os que não foram retirados.")] IReadOnlyList<DocumentoDoRecursoDto> Documentos)
{
    /// <summary>A marca da versão, que sai no cabeçalho <c>ETag</c>.</summary>
    [JsonIgnore]
    public string ETag { get; init; } = string.Empty;
}

/// <summary>Uma versão enviada do recurso. Vale a última.</summary>
public sealed record VersaoDoRecursoDto(int Versao, DateTimeOffset ApresentadaEm, bool Vale);
