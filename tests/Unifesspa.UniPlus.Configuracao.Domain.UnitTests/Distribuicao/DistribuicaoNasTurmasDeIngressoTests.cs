namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Distribuicao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Distribuicao;

public sealed class DistribuicaoNasTurmasDeIngressoTests
{
    private static readonly Guid Fernanda = Guid.CreateVersion7();
    private static readonly Guid Leandro = Guid.CreateVersion7();
    private static readonly Guid Helena = Guid.CreateVersion7();
    private static readonly Guid Turma1 = Guid.CreateVersion7();
    private static readonly Guid Turma2 = Guid.CreateVersion7();

    private static VagasLivresDaTurma Turma(Guid id, int numero, int vagas, int ano = 2027, int periodo = 2) =>
        new(id, ano, periodo, numero, vagas);

    [Fact(DisplayName = "A pessoa de melhor ordem entra na primeira turma e a seguinte na segunda")]
    public void Distribuir_MelhorOrdemVaiParaAPrimeiraTurma()
    {
        DistribuicaoNasTurmas resultado = DistribuicaoNasTurmasDeIngresso.Distribuir([Fernanda, Leandro], [Turma(Turma1, 1, 1), Turma(Turma2, 2, 1, periodo: 4)]);

        resultado.Turmas.Should().SatisfyRespectively(
            primeira => (primeira.TurmaId, primeira.Pessoas.Single()).Should().Be((Turma1, Fernanda)),
            segunda => (segunda.TurmaId, segunda.Pessoas.Single()).Should().Be((Turma2, Leandro)));
        resultado.SemTurma.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem passa do total de vagas fica sem turma")]
    public void Distribuir_MaisPessoasQueVagas_UltimaFicaSemTurma()
    {
        DistribuicaoNasTurmas resultado = DistribuicaoNasTurmasDeIngresso.Distribuir(
            [Fernanda, Leandro, Helena], [Turma(Turma1, 1, 1), Turma(Turma2, 2, 1, periodo: 4)]);

        resultado.SemTurma.Should().Equal(Helena);
    }

    [Fact(DisplayName = "Cada turma recebe até as vagas livres, sem passar delas, na ordem de classificação")]
    public void Distribuir_PreencheNaOrdemSemPassarDasVagas()
    {
        Guid quarta = Guid.CreateVersion7();
        Guid quinta = Guid.CreateVersion7();

        DistribuicaoNasTurmas resultado = DistribuicaoNasTurmasDeIngresso.Distribuir(
            [Fernanda, Leandro, Helena, quarta, quinta], [Turma(Turma1, 1, 2), Turma(Turma2, 2, 2, periodo: 4)]);

        resultado.Turmas[0].Pessoas.Should().Equal(Fernanda, Leandro);
        resultado.Turmas[1].Pessoas.Should().Equal(Helena, quarta);
        resultado.SemTurma.Should().Equal(quinta);
    }

    [Fact(DisplayName = "As turmas fora de ordem são ordenadas por ano, período e número antes de preencher")]
    public void Distribuir_OrdenaTurmasPorAnoPeriodoENumero()
    {
        Guid de2028 = Guid.CreateVersion7();
        Guid periodo4 = Guid.CreateVersion7();
        Guid numero2 = Guid.CreateVersion7();

        DistribuicaoNasTurmas resultado = DistribuicaoNasTurmasDeIngresso.Distribuir(
            [Fernanda, Leandro, Helena, Guid.CreateVersion7()],
            [Turma(de2028, 1, 1, ano: 2028), Turma(periodo4, 1, 1, periodo: 4), Turma(numero2, 2, 1), Turma(Turma1, 1, 1)]);

        resultado.Turmas.Select(static turma => turma.TurmaId).Should().Equal(Turma1, numero2, periodo4, de2028);
        resultado.Turmas[0].Pessoas.Should().Equal(Fernanda);
    }

    [Theory(DisplayName = "Turma sem vaga livre, ou com vagas negativas, não recebe ninguém e as pessoas seguem para a próxima")]
    [InlineData(0)]
    [InlineData(-2)]
    public void Distribuir_TurmaSemVagaLivre_NaoRecebe(int vagas)
    {
        DistribuicaoNasTurmas resultado = DistribuicaoNasTurmasDeIngresso.Distribuir(
            [Fernanda, Leandro], [Turma(Turma1, 1, vagas), Turma(Turma2, 2, 5, periodo: 4)]);

        resultado.Turmas[0].Pessoas.Should().BeEmpty();
        resultado.Turmas[1].Pessoas.Should().Equal(Fernanda, Leandro);
    }

    [Fact(DisplayName = "Sem turmas, todas as pessoas ficam sem turma, na ordem recebida; sem pessoas, as turmas ficam vazias")]
    public void Distribuir_SemTurmasOuSemPessoas()
    {
        DistribuicaoNasTurmasDeIngresso.Distribuir([Helena, Fernanda], []).SemTurma.Should().Equal(Helena, Fernanda);
        DistribuicaoNasTurmasDeIngresso.Distribuir([], [Turma(Turma1, 1, 3)]).Turmas.Should().ContainSingle().Which.Pessoas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A regra não reordena as pessoas: a ordem recebida é a ordem de classificação")]
    public void Distribuir_NaoReordenaAsPessoas()
    {
        DistribuicaoNasTurmas resultado = DistribuicaoNasTurmasDeIngresso.Distribuir([Helena, Fernanda, Leandro], [Turma(Turma1, 1, 3)]);

        resultado.Turmas[0].Pessoas.Should().Equal(Helena, Fernanda, Leandro);
    }
}
