namespace Unifesspa.UniPlus.Configuracao.Domain.Services;

/// <summary>Turma e suas vagas ainda disponíveis para distribuição.</summary>
public sealed record TurmaDisponivelParaDistribuicao(Guid Id, int AnoDeIngresso, int PeriodoDeIngresso, int Numero, int VagasLivres);

/// <summary>Atribuição das pessoas classificadas a uma turma.</summary>
public sealed record AtribuicaoDeTurma(Guid TurmaId, IReadOnlyList<Guid> Pessoas);

/// <summary>Resultado da distribuição, inclusive as pessoas que não encontraram vaga.</summary>
public sealed record ResultadoDaDistribuicao(IReadOnlyList<AtribuicaoDeTurma> Atribuicoes, IReadOnlyList<Guid> PessoasSemTurma);

/// <summary>Distribui pessoas em ordem de classificação pelas vagas disponíveis das turmas.</summary>
public static class DistribuicaoEntreTurmasDeIngresso
{
    public static ResultadoDaDistribuicao Distribuir(
        IReadOnlyList<Guid> pessoas,
        IReadOnlyList<TurmaDisponivelParaDistribuicao> turmas)
    {
        ArgumentNullException.ThrowIfNull(pessoas);
        ArgumentNullException.ThrowIfNull(turmas);
        var atribuicoes = new List<AtribuicaoDeTurma>();
        int indice = 0;
        foreach (TurmaDisponivelParaDistribuicao turma in turmas.Where(t => t.VagasLivres > 0).OrderBy(t => t.AnoDeIngresso).ThenBy(t => t.PeriodoDeIngresso).ThenBy(t => t.Numero))
        {
            atribuicoes.Add(Atribuir(turma, pessoas, ref indice));
        }

        return new ResultadoDaDistribuicao(atribuicoes, pessoas.Skip(indice).ToArray());
    }

    private static AtribuicaoDeTurma Atribuir(TurmaDisponivelParaDistribuicao turma, IReadOnlyList<Guid> pessoas, ref int indice)
    {
        var pessoasDaTurma = new List<Guid>();
        while (pessoasDaTurma.Count < turma.VagasLivres && indice < pessoas.Count)
        {
            pessoasDaTurma.Add(pessoas[indice++]);
        }

        return new AtribuicaoDeTurma(turma.Id, pessoasDaTurma);
    }
}
