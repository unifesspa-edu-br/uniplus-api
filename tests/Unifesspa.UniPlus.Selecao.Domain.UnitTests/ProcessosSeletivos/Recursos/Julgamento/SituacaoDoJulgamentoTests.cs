namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

/// <summary>A situação do julgamento se calcula do instante e da decisão registrada.</summary>
public sealed class SituacaoDoJulgamentoTests
{
    private static readonly DateTimeOffset Fim = BancaDeTeste.Dia(JulgamentoDeTeste.FimDoPrazo);

    [Theory(DisplayName = "Sem decisão, aguarda enquanto o prazo corre e fica pronto do instante do fim em diante")]
    [InlineData(-1, SituacaoDoJulgamento.AguardandoFimDoPrazo)]
    [InlineData(0, SituacaoDoJulgamento.ProntoParaJulgar)]
    [InlineData(1, SituacaoDoJulgamento.ProntoParaJulgar)]
    public void SemDecisao_DependeDoInstante(int ticksDepoisDoFim, SituacaoDoJulgamento esperada) =>
        new JulgamentoDeTeste().Julgamento.SituacaoEm(Fim, Fim.AddTicks(ticksDepoisDoFim)).Should().Be(esperada);

    [Fact(DisplayName = "Com decisão registrada, o julgamento está decidido")]
    public void ComDecisao_Decidido()
    {
        JulgamentoDeTeste julgamento = new();
        julgamento.Concluir();

        julgamento.Julgamento.SituacaoEm(Fim, BancaDeTeste.Dia(2)).Should().Be(SituacaoDoJulgamento.Decidido);
    }
}
