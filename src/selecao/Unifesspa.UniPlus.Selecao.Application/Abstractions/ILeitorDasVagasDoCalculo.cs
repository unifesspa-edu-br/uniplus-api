namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Lê, de um cálculo da classificação registrado, quem ocupou as vagas e em que modalidades cada pessoa concorria. Não autoriza nem
/// registra o acesso: quem chama já fez os dois.
/// </summary>
public interface ILeitorDasVagasDoCalculo
{
    /// <summary>Todas as pessoas com vaga e as vagas de todos os cursos.</summary>
    /// <returns>O que o cálculo decidiu sobre as vagas, ou nulo quando o processo não tem o cálculo.</returns>
    Task<VagasDoCalculo?> LerAsync(Guid processoSeletivoId, Guid calculoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Os códigos das modalidades em que cada inscrição concorria no curso quando o cálculo foi feito. A inscrição que não
    /// participa do curso não consta.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> ModalidadesAsync(
        Guid calculoId, Guid ofertaCursoOrigemId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);

    /// <summary>Quais das inscrições informadas participam do cálculo.</summary>
    Task<IReadOnlyList<Guid>> InscricoesDoCalculoAsync(
        Guid calculoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);
}

/// <summary>O que um cálculo decidiu sobre as vagas.</summary>
/// <param name="VersaoConfiguracaoId">A versão do edital que o cálculo leu.</param>
/// <param name="Classificados">Quem ocupou vaga, por curso e na ordem do preenchimento.</param>
/// <param name="Cursos">As vagas de cada curso, inclusive do que não classificou ninguém.</param>
public sealed record VagasDoCalculo(
    Guid VersaoConfiguracaoId, SituacaoDoCalculo Situacao, DateTimeOffset CalculadoEm,
    IReadOnlyList<ClassificadoNoCalculo> Classificados, IReadOnlyList<VagasDoCursoNoCalculo> Cursos);

/// <summary>Uma pessoa com vaga no cálculo. A representação em texto não mostra a modalidade nem a nota.</summary>
/// <param name="Posicao">A posição da pessoa entre todas as do curso.</param>
public sealed record ClassificadoNoCalculo(
    Guid InscricaoId, Guid OfertaCursoOrigemId, string ModalidadeUtilizada, string ModalidadeDaVaga, int OrdemDoPreenchimento,
    int Posicao, decimal NotaFinal, bool AcrescimoAplicado)
{
    public override string ToString() => $"{nameof(ClassificadoNoCalculo)} {InscricaoId}";
}

/// <summary>As vagas de um curso, somadas as modalidades.</summary>
public sealed record VagasDoCursoNoCalculo(Guid OfertaCursoOrigemId, int Ofertadas, int SemCandidato);
