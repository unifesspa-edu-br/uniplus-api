namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um período em que a pessoa atua numa banca: como titular com designação registrada e não revogada, ou como substituta.
/// Sem fim, a designação não tem data de término.
/// </summary>
public sealed record AtuacaoDaPessoaEmBanca(Guid BancaId, DateTimeOffset Inicio, DateTimeOffset? Fim);

/// <summary>Lê o que uma pessoa faz nas bancas de um processo seletivo.</summary>
public interface IAtuacoesDaPessoaNasBancas
{
    /// <summary>
    /// As atuações da pessoa, como titular ou como substituta, nas bancas do processo diferentes da informada, que se
    /// sobrepõem ao período dado. Uma única consulta por pessoa.
    /// </summary>
    Task<IReadOnlyList<AtuacaoDaPessoaEmBanca>> ObterEmOutrasBancasAsync(Guid processoId, Guid bancaAtualId,
        PessoaDaBanca pessoa, PeriodoDaSubstituicao periodo, CancellationToken cancellationToken);
}
