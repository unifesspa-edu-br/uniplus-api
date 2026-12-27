namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

/// <summary>A situação do julgamento se calcula do instante, do fim do prazo e da decisão registrada.</summary>
public sealed class SituacaoDoJulgamentoTests
{
    private static readonly DateTimeOffset Fim = BancaDeTeste.Dia(JulgamentoDeTeste.FimDoPrazo);
    private static readonly InicioDoJulgamento SemReexame = new(Fim, DocumentosPorConcluir: 0);
    private static readonly InicioDoJulgamento ComReexame = new(Fim, DocumentosPorConcluir: 1);

    [Theory(DisplayName = "Sem decisão, aguarda enquanto o prazo corre e fica pronto do instante do fim em diante")]
    [InlineData(-1, SituacaoDoJulgamento.AguardandoFimDoPrazo)]
    [InlineData(0, SituacaoDoJulgamento.ProntoParaJulgar)]
    [InlineData(1, SituacaoDoJulgamento.ProntoParaJulgar)]
    public void SemDecisao_DependeDoInstante(int ticksDepoisDoFim, SituacaoDoJulgamento esperada) =>
        new JulgamentoDeTeste().Julgamento.SituacaoEm(SemReexame, Fim.AddTicks(ticksDepoisDoFim)).Should().Be(esperada);

    [Theory(DisplayName = "Com documento por reexaminar, aguarda o prazo e, do fim dele em diante, o reexame")]
    [InlineData(-1, SituacaoDoJulgamento.AguardandoFimDoPrazo)]
    [InlineData(0, SituacaoDoJulgamento.AguardandoReexame)]
    public void ComDocumentoPorReexaminar_AguardaOReexame(int ticksDepoisDoFim, SituacaoDoJulgamento esperada) =>
        new JulgamentoDeTeste().Julgamento.SituacaoEm(ComReexame, Fim.AddTicks(ticksDepoisDoFim)).Should().Be(esperada);

    [Fact(DisplayName = "Com decisão registrada, o julgamento está decidido")]
    public void ComDecisao_Decidido()
    {
        JulgamentoDeTeste julgamento = new();
        julgamento.Concluir();

        julgamento.Julgamento.SituacaoEm(ComReexame, BancaDeTeste.Dia(2)).Should().Be(SituacaoDoJulgamento.Decidido);
    }

    [Theory(DisplayName = "A decisão só altera a situação a partir do instante em que foi tomada")]
    [InlineData(-1, SituacaoDoJulgamento.ProntoParaJulgar)]
    [InlineData(0, SituacaoDoJulgamento.Decidido)]
    [InlineData(1, SituacaoDoJulgamento.Decidido)]
    public void DecisaoPosteriorAoInstante_NaoAlteraSituacao(int ticks, SituacaoDoJulgamento esperada)
    {
        JulgamentoDeTeste julgamento = new();
        DateTimeOffset decididaEm = julgamento.Concluir().DecididaEm;

        julgamento.Julgamento.SituacaoEm(SemReexame, decididaEm.AddTicks(ticks)).Should().Be(esperada);
    }

    [Theory(DisplayName = "Com vários recursos, o prazo do julgamento é o que termina por último, em qualquer ordem de chegada")]
    [InlineData(1, 3)]
    [InlineData(3, 1)]
    public void VariosRecursos_ValeOUltimoPrazo(int primeiro, int segundo)
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeTeste.Aberto();
        Dictionary<Guid, PrazoDaDecisaoRecorrida> prazos = new()
        {
            [Receber(julgamento)] = Prazo(primeiro),
            [Receber(julgamento)] = Prazo(segundo),
            [Guid.CreateVersion7()] = Prazo(9),
        };

        julgamento.FimDoPrazo(prazos).Should().Be(BancaDeTeste.Dia(3));
    }

    [Fact(DisplayName = "O julgamento espera pelo documento por reexaminar de qualquer um dos recursos que reúne")]
    public void VariosRecursos_SomaOQueFaltaDeCadaUm()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeTeste.Aberto();
        Guid primeiro = Receber(julgamento);
        Guid segundo = Receber(julgamento);
        Dictionary<Guid, PrazoDaDecisaoRecorrida> prazos = new() { [primeiro] = Prazo(1), [segundo] = Prazo(3) };

        julgamento.InicioCom(prazos, new Dictionary<Guid, int> { [segundo] = 2, [Guid.CreateVersion7()] = 5 })
            .Should().Be(new InicioDoJulgamento(BancaDeTeste.Dia(3), DocumentosPorConcluir: 2));
    }

    private static Guid Receber(JulgamentoDeRecurso julgamento)
    {
        DecisaoContestadaNoRecurso recorrida = DecisaoRecorridaDeTeste.Do(julgamento);
        julgamento.Receber(recorrida);
        return recorrida.Id;
    }

    private static PrazoDaDecisaoRecorrida Prazo(int diaDoFim) => new(BancaDeTeste.Dia(diaDoFim), BancaDeTeste.Dia(diaDoFim), Guid.CreateVersion7());
}
