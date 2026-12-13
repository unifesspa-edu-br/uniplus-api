namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao.FaseDaRetificacaoDeTeste;

public sealed class BancasNovasEmFasesConcluidasTests
{
    [Fact]
    public void Conferir_BancaNovaNaFaseConcluida_RecusaNaBanca()
    {
        FaseCronograma publicada = FaseEncerrada();
        FaseCronograma alterada = ComJanela(publicada, publicada.Inicio, publicada.Fim);
        alterada.IncluirBancas([BancasDeTeste.DeRecursosDaFase()]);
        IReadOnlyList<FieldError> erros = Conferir(publicada, alterada, [], [], Iniciadas(publicada));
        erros.Select(e => (e.Field, e.Error.Code, e.Error.Message)).Should().Equal(
            ("fases[0].bancasRequeridas[0]", RetificacaoErrorCodes.BancaNovaEmFaseConcluida,
            $"A fase {publicada.Citacao} já foi concluída; uma banca nova nela não pode ser incluída na retificação."));
    }

    [Fact]
    public void Conferir_BancaNovaNaEtapaDeFaseConcluida_RecusaNaBanca()
    {
        FaseCronograma fase = FaseEncerrada();
        Guid id = Guid.CreateVersion7();
        EtapaProcesso publicada = EtapaComPeso(id, "Etapa", 1, fase.Codigo);
        EtapaProcesso alterada = EtapaComPeso(id, "Etapa", 1, fase.Codigo);
        alterada.IncluirBancas([BancasDeTeste.DeRecursosDaEtapa()]);
        IReadOnlyList<FieldError> erros = Conferir(fase, fase, [publicada], [alterada], Iniciadas(fase));
        erros.Select(e => (e.Field, e.Error.Code, e.Error.Message)).Should().Equal(
            ("etapas[0].bancas[0]", RetificacaoErrorCodes.BancaNovaEmFaseConcluida,
            $"A fase {fase.Citacao} já foi concluída; uma banca nova nela não pode ser incluída na retificação."));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Conferir_BancaNovaEmFaseNaoConcluida_Aceita(bool iniciada)
    {
        FaseCronograma fase = Fase(1, "PROVA", (Instante.AddDays(-2), Instante.AddDays(1)));
        FaseCronograma alterada = ComJanela(fase, fase.Inicio, fase.Fim);
        alterada.IncluirBancas([BancasDeTeste.DeRecursosDaFase()]);
        Conferir(fase, alterada, [], [], iniciada ? Iniciadas(fase) : Iniciadas()).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_BancaNovaEEtapaNova_AcumulaRecusasNaOrdem()
    {
        FaseCronograma fase = FaseEncerrada();
        FaseCronograma alterada = ComJanela(fase, fase.Inicio, fase.Fim);
        alterada.IncluirBancas([BancasDeTeste.DeRecursosDaFase()]);
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Etapa", 1, fase.Codigo);
        Conferir(fase, alterada, [], [etapa], Iniciadas(fase)).Select(e => e.Error.Code).Should().Equal(
            RetificacaoErrorCodes.EtapaNovaEmFaseIniciada, RetificacaoErrorCodes.BancaNovaEmFaseConcluida);
    }

    private static FaseCronograma FaseEncerrada() => Fase(1, "PROVA", (Instante.AddDays(-2), Instante.AddDays(-1)));

    private static IReadOnlyList<FieldError> Conferir(FaseCronograma publicada, FaseCronograma alterada,
        EtapaProcesso[] etapasPublicadas, EtapaProcesso[] etapas, Unifesspa.UniPlus.Selecao.Domain.ValueObjects.FasesIniciadas iniciadas) =>
        ConferenciaDosPrazosDaRetificacao.Conferir([alterada], etapas, new AndamentoDasFases([publicada], etapasPublicadas, Dados(iniciadas)));
}
