namespace Unifesspa.UniPlus.Configuracao.Application.DTOs;

using System.Text.Json.Serialization;

/// <summary>
/// DTO de resposta HTTP de uma turma de ingresso: o identificador da turma no Uni+ (o que o envio ao sistema acadêmico cita),
/// a oferta a que pertence e os seis campos declarados. Suporta HATEOAS Level 1 via <c>_links</c> (ADR-0029).
/// </summary>
public sealed record TurmaDeIngressoDto(
    Guid Id,
    Guid OfertaCursoId,
    int Numero,
    string Nome,
    int AnoDeIngresso,
    int PeriodoDeIngresso,
    int TotalDeVagas,
    string IdentificadorDoCurriculoNoSistemaAcademico)
{
    [JsonPropertyName("_links")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? Links { get; init; }
}
