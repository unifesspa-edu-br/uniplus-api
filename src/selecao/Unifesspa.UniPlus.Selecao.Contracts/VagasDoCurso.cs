namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>As vagas de um curso no resultado.</summary>
/// <param name="OfertaCursoId">A oferta de curso, como a inscrição a cita.</param>
/// <param name="Ofertadas">Quantas vagas o curso ofertou.</param>
/// <param name="SemCandidato">Quantas ficaram sem ninguém.</param>
public sealed record VagasDoCurso(Guid OfertaCursoId, int Ofertadas, int SemCandidato);
