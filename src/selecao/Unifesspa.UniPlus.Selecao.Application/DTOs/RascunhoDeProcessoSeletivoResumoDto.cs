namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.Text.Json.Serialization;

/// <summary>Dados de um rascunho na listagem.</summary>
/// <param name="Id">Identificador do rascunho.</param>
/// <param name="Nome">Nome do processo; nulo quando o documento ainda não tem nome.</param>
/// <param name="UnidadeAdministradoraOrigemId">Identificador da unidade administradora.</param>
/// <param name="Revisao">Revisão igual à informada no ETag da leitura do rascunho.</param>
/// <param name="AtualizadoEm">Instante da criação ou da última substituição aceita.</param>
public sealed record RascunhoDeProcessoSeletivoResumoDto(
    Guid Id, string? Nome,
    Guid UnidadeAdministradoraOrigemId, int Revisao, DateTimeOffset AtualizadoEm)
{
    /// <summary>Endereços de leitura e de conformidade do rascunho.</summary>
    [JsonPropertyName("_links")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? Links { get; init; }
}
