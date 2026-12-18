namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Services;

public sealed class DistribuicaoEntreTurmasDeIngressoTests
{
    [Fact]
    public void Distribuir_TurmasForaDeOrdemEExcedente_RespeitaOrdemEDevolveExcedente()
    {
        Guid[] pessoas = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Guid primeira = Guid.NewGuid();
        Guid segunda = Guid.NewGuid();
        Guid terceira = Guid.NewGuid();
        TurmaDisponivelParaDistribuicao[] turmas = TurmasForaDeOrdem(primeira, segunda, terceira);

        ResultadoDaDistribuicao resultado = DistribuicaoEntreTurmasDeIngresso.Distribuir(pessoas, turmas);

        resultado.Atribuicoes.Select(a => a.TurmaId).Should().Equal(primeira, segunda, terceira);
        resultado.Atribuicoes.SelectMany(a => a.Pessoas).Should().Equal(pessoas.Take(3));
        resultado.PessoasSemTurma.Should().Equal(pessoas[3]);
    }

    [Fact]
    public void Distribuir_PeriodosDistintos_OrdenaAntesDoNumero()
    {
        Guid pessoa = Guid.NewGuid();
        Guid anterior = Guid.NewGuid();
        Guid posterior = Guid.NewGuid();
        TurmaDisponivelParaDistribuicao[] turmas = [new(posterior, 2027, 4, 1, 1), new(anterior, 2027, 2, 2, 1)];

        ResultadoDaDistribuicao resultado = DistribuicaoEntreTurmasDeIngresso.Distribuir([pessoa], turmas);

        resultado.Atribuicoes[0].TurmaId.Should().Be(anterior);
        resultado.Atribuicoes[0].Pessoas.Should().Equal(pessoa);
        resultado.PessoasSemTurma.Should().BeEmpty();
    }

    private static TurmaDisponivelParaDistribuicao[] TurmasForaDeOrdem(Guid primeira, Guid segunda, Guid terceira) =>
    [
        new(terceira, 2028, 1, 1, 1),
        new(segunda, 2027, 2, 2, 1),
        new(primeira, 2027, 2, 1, 1),
    ];

    [Fact]
    public void Distribuir_SemVagasOuTurmas_PreservaPessoasSemTurma()
    {
        Guid pessoa = Guid.NewGuid();
        TurmaDisponivelParaDistribuicao turma = new(Guid.NewGuid(), 2027, 1, 1, 0);

        ResultadoDaDistribuicao resultado = DistribuicaoEntreTurmasDeIngresso.Distribuir([pessoa], [turma]);
        ResultadoDaDistribuicao semTurmas = DistribuicaoEntreTurmasDeIngresso.Distribuir([pessoa], []);

        resultado.Atribuicoes.Should().BeEmpty();
        resultado.PessoasSemTurma.Should().Equal(pessoa);
        semTurmas.PessoasSemTurma.Should().Equal(pessoa);
    }
}
