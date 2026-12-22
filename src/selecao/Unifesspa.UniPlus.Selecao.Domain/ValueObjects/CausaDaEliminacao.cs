namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Por que uma edição do ENEM indicada pela pessoa candidata não serve: uma regra do edital a elimina ou o INEP não devolveu resultado.</summary>
/// <param name="Situacao">A situação da edição: eliminada ou sem resultado.</param>
/// <param name="PosicaoDaRegra">
/// O índice da regra na lista do processo, a partir de zero; nulo na edição sem resultado. É a posição, e não o código, porque a mesma regra
/// pode aparecer mais de uma vez com parâmetros diferentes, como a nota mínima da Redação e a de outra área.
/// </param>
public sealed record CausaDaEliminacao(SituacaoDaEdicaoComparada Situacao, int? PosicaoDaRegra);
