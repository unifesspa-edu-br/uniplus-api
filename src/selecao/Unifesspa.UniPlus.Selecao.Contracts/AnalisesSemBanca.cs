namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>As análises de uma fase que não têm banca para as pessoas convocadas, na ordem do edital.</summary>
/// <param name="SemBancaPrevista">Aquelas em que nenhuma banca do edital atende alguma das modalidades.</param>
/// <param name="SemBancaPronta">Aquelas em que nenhuma das bancas que atendem a modalidade está confirmada, completa e não encerrada.</param>
public sealed record AnalisesSemBanca(IReadOnlyList<AnaliseSemBanca> SemBancaPrevista, IReadOnlyList<AnaliseSemBanca> SemBancaPronta);
