namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class SituacaoDaVotacaoTests
{
    [Theory]
    [InlineData(false, SituacaoDaVotacao.AguardaParecer)]
    [InlineData(true, SituacaoDaVotacao.Concluida)]
    public void Situacao_VotacaoDecidida_DependeDoParecer(bool temParecer, SituacaoDaVotacao esperada)
    {
        AvaliacaoEmVotacaoDeTeste avaliacao = new AvaliacaoEmVotacaoDeTeste().Decidida();

        avaliacao.Votacoes.SituacaoCom(temParecer).Should().Be(esperada);
    }

    // O parecer que vale para o cadastro pode ser anterior à votação, e não a encerra.
    [Fact]
    public void Situacao_VotacaoAberta_ContinuaAbertaMesmoComParecer() =>
        new AvaliacaoEmVotacaoDeTeste().Votacoes.SituacaoCom(temParecerVigente: true).Should().Be(SituacaoDaVotacao.Aberta);
}
