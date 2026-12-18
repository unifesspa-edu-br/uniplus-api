namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A pergunta única do domínio "a fase pode começar?": toda decisão de início de fase passa por aqui, seja pelo período
/// que chegou ou por um dado registrado, para que nenhuma condição seja conferida num caminho e esquecida em outro.
/// </summary>
public static class CondicoesDoInicioDaFase
{
    internal const string FaseAnteriorNaoConcluida = "CondicoesDoInicioDaFase.FaseAnteriorNaoConcluida";

    /// <summary>
    /// Se a fase pode começar com o primeiro dado que a iniciaria. A fase só começa com todas as fases anteriores exigidas
    /// concluídas no instante da avaliação: responde sim, com o instante em que a fase começa, o maior entre o do dado e o da
    /// conclusão das anteriores, ou não, com o motivo da recusa. Fase anterior que não consta das conclusões não está
    /// concluída, e a que concluiu depois do instante da avaliação ainda não estava concluída nele. O dado registrado é
    /// avaliado no instante dele, e o período que chegou, no instante em que a fase é consultada.
    /// </summary>
    /// <param name="primeiroDado">O primeiro dado que iniciaria a fase.</param>
    /// <param name="fasesAnterioresExigidas">As fases, pelo tipo de fase de origem, que precisam estar concluídas.</param>
    /// <param name="conclusoesDasFases">O instante de conclusão de cada fase já concluída, pelo tipo de fase de origem.</param>
    /// <param name="instanteDaAvaliacao">O instante em que as conclusões das anteriores precisam já valer.</param>
    public static Result<DateTimeOffset> PodeComecar(
        DadoQuePodeIniciarAFase primeiroDado,
        IReadOnlyList<Guid> fasesAnterioresExigidas,
        IReadOnlyDictionary<Guid, DateTimeOffset> conclusoesDasFases,
        DateTimeOffset instanteDaAvaliacao)
    {
        ArgumentNullException.ThrowIfNull(primeiroDado);
        ArgumentNullException.ThrowIfNull(fasesAnterioresExigidas);
        ArgumentNullException.ThrowIfNull(conclusoesDasFases);

        return AnterioresConcluidas(fasesAnterioresExigidas, conclusoesDasFases, instanteDaAvaliacao)
            ? Result<DateTimeOffset>.Success(InicioDaFase(primeiroDado, fasesAnterioresExigidas, conclusoesDasFases))
            : Result<DateTimeOffset>.Failure(new DomainError(FaseAnteriorNaoConcluida, "A fase só começa quando a fase anterior, na ordem do cronograma, está concluída."));
    }

    private static bool AnterioresConcluidas(
        IReadOnlyList<Guid> exigidas, IReadOnlyDictionary<Guid, DateTimeOffset> conclusoes, DateTimeOffset instante) =>
        exigidas.All(fase => conclusoes.TryGetValue(fase, out DateTimeOffset conclusao) && conclusao <= instante);

    private static DateTimeOffset InicioDaFase(
        DadoQuePodeIniciarAFase primeiroDado, IReadOnlyList<Guid> exigidas, IReadOnlyDictionary<Guid, DateTimeOffset> conclusoes) =>
        exigidas.Select(fase => conclusoes[fase]).Append(primeiroDado.Instante).Max();
}
