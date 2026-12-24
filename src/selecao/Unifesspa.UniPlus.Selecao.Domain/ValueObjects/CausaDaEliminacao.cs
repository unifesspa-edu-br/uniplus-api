namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Por que uma edição do ENEM indicada pela pessoa candidata não serve: uma regra do edital a elimina ou o INEP não devolveu resultado.</summary>
/// <param name="Situacao">A situação da edição: eliminada ou sem resultado.</param>
/// <param name="PosicaoDaRegra">
/// O índice da regra na lista do processo, a partir de zero; nulo na edição sem resultado. É a posição, e não o código, porque a mesma regra
/// pode aparecer mais de uma vez com parâmetros diferentes, como a nota mínima da Redação e a de outra área.
/// </param>
public sealed record CausaDaEliminacao(SituacaoDaEdicaoComparada Situacao, int? PosicaoDaRegra)
{
    /// <param name="edicao">A edição, com as eliminações dela carregadas.</param>
    /// <returns>As causas da edição, sem ordem definida; vazia na edição válida.</returns>
    public static IReadOnlyList<CausaDaEliminacao> Da(EdicaoComparadaNaNota edicao)
    {
        ArgumentNullException.ThrowIfNull(edicao);
        return edicao.Situacao switch
        {
            // A regra de falta também atinge a edição sem resultado, mas a causa que se informa é não ter resultado.
            SituacaoDaEdicaoComparada.SemResultado => [new(SituacaoDaEdicaoComparada.SemResultado, null)],
            SituacaoDaEdicaoComparada.Eliminada => [.. edicao.Eliminacoes.Select(static eliminacao =>
                new CausaDaEliminacao(SituacaoDaEdicaoComparada.Eliminada, eliminacao.PosicaoDaRegra))],
            _ => [],
        };
    }

    /// <summary>
    /// As causas na ordem em que se mostram, sem repetição: a falta em dia de prova, as demais regras na ordem do edital e, por último, a
    /// edição sem resultado no INEP.
    /// </summary>
    /// <param name="causas">As de uma edição ou as de várias juntas.</param>
    /// <param name="avaliacao">A avaliação da versão publicada que o cálculo usou.</param>
    /// <exception cref="ArgumentException">A avaliação não tem a regra de alguma causa.</exception>
    public static IReadOnlyList<CausaDaEliminacao> NaOrdemDeApresentacao(IEnumerable<CausaDaEliminacao> causas, AvaliacaoDeclarada avaliacao)
    {
        ArgumentNullException.ThrowIfNull(causas);
        ArgumentNullException.ThrowIfNull(avaliacao);
        return [.. causas.Distinct()
            .OrderBy(static causa => causa.PosicaoDaRegra is null)
            .ThenByDescending(causa => causa.PosicaoDaRegra is { } posicao
                && ParametrosDaRegra(posicao, avaliacao) is ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem)
            .ThenBy(static causa => causa.PosicaoDaRegra)];
    }

    /// <exception cref="ArgumentException">A avaliação não tem regra de eliminação nessa posição.</exception>
    internal static ParametrosRegraEliminacao ParametrosDaRegra(int posicao, AvaliacaoDeclarada avaliacao) =>
        avaliacao.Classificacao?.RegrasEliminacao.ElementAtOrDefault(posicao)?.Parametros
        ?? throw new ArgumentException($"A avaliação informada não tem a regra de eliminação {posicao}.", nameof(posicao));
}
