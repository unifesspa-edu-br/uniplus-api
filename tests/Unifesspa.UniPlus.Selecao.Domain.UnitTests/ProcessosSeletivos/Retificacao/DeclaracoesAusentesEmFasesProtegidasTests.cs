namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static FaseDaRetificacaoDeTeste;

public sealed class DeclaracoesAusentesEmFasesProtegidasTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void DaVersao_FaseIniciadaOuConcluida_PreservaAusenciaDaEtapa(bool terminou, bool iniciada)
    {
        FaseCronograma fase = Fase(1, "PROVA", (Instante.AddDays(-3), Instante.AddDays(terminou ? -1 : 1)));
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Etapa", 1, fase.Codigo);
        AndamentoDasFases andamento = new([fase], [etapa], Dados(iniciada ? Iniciadas(fase) : Iniciadas()));

        DeclaracoesAusentesEmFasesProtegidas ausencias = DeclaracoesAusentesEmFasesProtegidas.DaVersao(
            new CronogramaDeclarado(null, null, [fase]), new AvaliacaoDeclarada([etapa], [], null), andamento);

        ausencias.CondicaoDaEtapa(etapa.Chave).Should().Be(iniciada);
    }

    [Fact]
    public void Nenhuma_PrimeiraPublicacao_NaoProtegeDeclaracao()
    {
        DeclaracoesAusentesEmFasesProtegidas.Nenhuma().CondicaoDaEtapa(ChaveDe("etapa")).Should().BeFalse();
    }
}
