namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O que o cálculo do resultado definitivo publicado decidiu sobre as vagas.</summary>
/// <param name="AtoId">O ato que publica o resultado; numa correção, o da última.</param>
/// <param name="ClassificadosNasVagas">Quem tem vaga, em todos os cursos.</param>
/// <param name="Vagas">As vagas de cada curso, inclusive do que não classificou ninguém.</param>
public sealed record ClassificacaoDefinitiva(
    Guid AtoId,
    IReadOnlyList<ClassificadoParaAVaga> ClassificadosNasVagas,
    IReadOnlyList<VagasDoCurso> Vagas);
