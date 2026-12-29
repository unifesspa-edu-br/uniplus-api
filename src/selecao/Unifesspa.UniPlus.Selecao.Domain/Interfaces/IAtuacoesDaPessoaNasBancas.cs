namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um período em que a pessoa atua numa banca: como titular com designação registrada e não revogada, ou como substituta.
/// Sem fim, a designação não tem data de término.
/// </summary>
public sealed record AtuacaoDaPessoaEmBanca(Guid BancaId, DateTimeOffset Inicio, DateTimeOffset? Fim);

/// <summary>Uma pessoa e o período em que ela é titular ou substituta de uma banca.</summary>
public sealed record AtuacaoDeTitularEmBanca(PessoaDaBanca Pessoa, AtuacaoDaPessoaEmBanca Atuacao);

/// <summary>Lê o que uma pessoa faz nas bancas de um processo seletivo. A banca encerrada fica de fora: nela ninguém mais atua.</summary>
/// <summary>Uma designação da pessoa que ainda vale: em montagem, vigente ou futura.</summary>
public sealed record DesignacaoAtualDaPessoa(
    string Emissor, string ContaId, Guid BancaId, Guid? PortariaId, TitularidadeNaBanca Titularidade, FuncaoNaBanca Funcao, bool EmMontagem)
{
    public override string ToString() => $"{nameof(DesignacaoAtualDaPessoa)} {{ BancaId = {BancaId} }}";
}

public interface IAtuacoesDaPessoaNasBancas
{
    /// <summary>As designações das pessoas nas bancas do processo, em montagem ou registradas vigentes ou futuras.</summary>
    Task<IReadOnlyList<DesignacaoAtualDaPessoa>> ListarDesignacoesAtuaisAsync(
        Guid processoId, IReadOnlyCollection<PessoaDaBanca> pessoas, IReadOnlyCollection<Guid> bancas, DateTimeOffset instante, CancellationToken cancellationToken);

    /// <summary>
    /// Se a pessoa consta em alguma designação da portaria: registrada, mesmo que depois revogada, ou em montagem, como a
    /// que fica na banca encerrada.
    /// </summary>
    Task<bool> ConstaEmDesignacaoDaPortariaAsync(Guid portariaId, PessoaDaBanca pessoa, CancellationToken cancellationToken);

    /// <summary>
    /// As atuações da pessoa, como titular ou como substituta, nas bancas do processo diferentes da informada, que se
    /// sobrepõem ao período dado. Uma única consulta por pessoa.
    /// </summary>
    Task<IReadOnlyList<AtuacaoDaPessoaEmBanca>> ObterEmOutrasBancasAsync(Guid processoId, Guid bancaAtualId,
        PessoaDaBanca pessoa, PeriodoDaSubstituicao periodo, CancellationToken cancellationToken);

    /// <summary>
    /// As atuações, como titular de designação registrada e não revogada ou como substituta, que as pessoas informadas têm
    /// nas bancas do processo diferentes da informada, de qualquer período. Uma única consulta para todas as pessoas.
    /// </summary>
    Task<IReadOnlyList<AtuacaoDeTitularEmBanca>> ObterTitularesEmOutrasBancasAsync(Guid processoId, Guid bancaAtualId,
        IReadOnlyCollection<PessoaDaBanca> pessoas, CancellationToken cancellationToken);

    /// <summary>
    /// Quem atua na banca, como titular de designação registrada e não revogada ou como substituta, de qualquer período, inclusive
    /// futuro. Uma única consulta.
    /// </summary>
    Task<IReadOnlyList<AtuacaoDeTitularEmBanca>> ObterNaBancaAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken);
}
