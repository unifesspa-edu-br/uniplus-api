namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

/// <summary>A declaração de uma turma de ingresso depois de conferida: nenhum campo ausente e os textos sem espaço nas pontas.</summary>
internal sealed record CamposDaTurmaDeIngresso(
    int Numero,
    string Nome,
    int AnoDeIngresso,
    int PeriodoDeIngresso,
    int TotalDeVagas,
    string IdentificadorDoCurriculoNoSistemaAcademico);
