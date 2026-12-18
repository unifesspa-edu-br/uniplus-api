namespace Unifesspa.UniPlus.Configuracao.Application.DTOs;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;

public sealed record TurmaDeIngressoDto(
    Guid Id, Guid OfertaCursoId, int Numero, string Nome, int AnoDeIngresso, int PeriodoDeIngresso,
    int TotalDeVagas, string IdentificadorDoCurriculoNoSistemaAcademico)
{
    [JsonPropertyName("_links")]
    public IReadOnlyDictionary<string, string>? Links { get; init; }

    public static TurmaDeIngressoDto De(TurmaDeIngresso turma)
    {
        ArgumentNullException.ThrowIfNull(turma);
        return new(turma.Id, turma.OfertaCursoId, turma.Numero, turma.Nome, turma.AnoDeIngresso, turma.PeriodoDeIngresso,
            turma.TotalDeVagas, turma.IdentificadorDoCurriculoNoSistemaAcademico);
    }
}
