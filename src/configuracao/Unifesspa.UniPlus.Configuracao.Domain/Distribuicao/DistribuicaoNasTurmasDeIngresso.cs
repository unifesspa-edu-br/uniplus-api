namespace Unifesspa.UniPlus.Configuracao.Domain.Distribuicao;

/// <summary>
/// As vagas que uma turma de ingresso ainda tem a preencher num envio. Quem envia calcula as vagas livres: a mesma turma pode
/// receber pessoas em mais de um envio, e a regra só preenche o que lhe é dito que sobra.
/// </summary>
public sealed record VagasLivresDaTurma(Guid TurmaId, int AnoDeIngresso, int PeriodoDeIngresso, int Numero, int VagasLivres);

/// <summary>As pessoas que ficaram em uma turma, na ordem de classificação.</summary>
public sealed record PessoasDaTurma(Guid TurmaId, IReadOnlyList<Guid> Pessoas);

/// <summary>Quem entrou em cada turma (na ordem das turmas) e quem ficou sem turma por falta de vaga.</summary>
public sealed record DistribuicaoNasTurmas(IReadOnlyList<PessoasDaTurma> Turmas, IReadOnlyList<Guid> SemTurma);

/// <summary>
/// A regra que reparte as pessoas habilitadas entre as turmas de ingresso de uma oferta no envio ao sistema acadêmico: a pessoa
/// de melhor ordem de classificação geral entra na primeira turma, e as seguintes preenchem as turmas na ordem, sem passar das
/// vagas de cada uma. Regra pura, sem banco nem chamada.
/// </summary>
public static class DistribuicaoNasTurmasDeIngresso
{
    /// <summary>
    /// Reparte as pessoas, que chegam já em ordem de classificação geral (a primeira primeiro) e não são reordenadas, pelas
    /// turmas ordenadas por ano de ingresso, depois período de ingresso, depois número. Turma sem vaga livre não recebe
    /// ninguém; quem passa do total de vagas fica sem turma.
    /// </summary>
    public static DistribuicaoNasTurmas Distribuir(
        IReadOnlyList<Guid> pessoasEmOrdemDeClassificacao, IReadOnlyList<VagasLivresDaTurma> turmas)
    {
        ArgumentNullException.ThrowIfNull(pessoasEmOrdemDeClassificacao);
        ArgumentNullException.ThrowIfNull(turmas);

        List<PessoasDaTurma> preenchidas = [];
        int proxima = 0;
        foreach (VagasLivresDaTurma turma in EmOrdemDeEnchimento(turmas))
        {
            int quantas = Math.Clamp(turma.VagasLivres, 0, pessoasEmOrdemDeClassificacao.Count - proxima);
            preenchidas.Add(new(turma.TurmaId, [.. pessoasEmOrdemDeClassificacao.Skip(proxima).Take(quantas)]));
            proxima += quantas;
        }

        return new(preenchidas, [.. pessoasEmOrdemDeClassificacao.Skip(proxima)]);
    }

    private static IEnumerable<VagasLivresDaTurma> EmOrdemDeEnchimento(IReadOnlyList<VagasLivresDaTurma> turmas) =>
        turmas.OrderBy(static turma => turma.AnoDeIngresso).ThenBy(static turma => turma.PeriodoDeIngresso).ThenBy(static turma => turma.Numero);
}
