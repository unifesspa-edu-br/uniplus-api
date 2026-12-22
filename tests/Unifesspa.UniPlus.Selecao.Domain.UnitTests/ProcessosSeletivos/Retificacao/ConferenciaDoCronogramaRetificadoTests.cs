namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static FaseDaRetificacaoDeTeste;

public sealed class ConferenciaDoCronogramaRetificadoTests
{
    [Fact]
    public void Conferir_FaseNaoIniciadaRetirada_NaoRecusa()
    {
        FaseCronograma fase = Fase(1, "PROVA");
        Conferir([RetiradaFase(fase)], [fase], [], Dados(Iniciadas()), [], []).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseIniciadaRetirada_RecusaNoPonteiro()
    {
        FaseCronograma fase = Fase(1, "PROVA");
        Conferir([RetiradaFase(fase)], [fase], [], Dados(Iniciadas(fase)), [], [])
            .Select(e => (e.Error.Code, e.Field)).Should().Equal((FaseCronogramaErrorCodes.FaseIniciadaNaoSaiDoCronograma, "/cronograma/fases/0"));
    }

    [Fact]
    public void Conferir_BancaRetiradaComAChaveDeFaseIniciadaMantida_NaoRecusa()
    {
        FaseCronograma fase = Fase(1, "PROVA");
        Conferir([RetiradaBanca(fase)], [fase], [], Dados(Iniciadas(fase)), [fase], []).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseIniciadaRetiradaComBancaDeMesmaChave_RecusaNoPonteiroDaFase()
    {
        FaseCronograma fase = Fase(1, "PROVA");
        Conferir([RetiradaBanca(fase), RetiradaFase(fase)], [fase], [], Dados(Iniciadas(fase)), [], [])
            .Select(e => (e.Error.Code, e.Field)).Should().Equal((FaseCronogramaErrorCodes.FaseIniciadaNaoSaiDoCronograma, "/cronograma/fases/0"));
    }

    [Fact]
    public void Conferir_EtapaNaoIniciadaComIrmaIniciada_NaoRecusa()
    {
        EtapaProcesso retirada = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, "PROVA");
        EtapaProcesso mantida = EtapaComPeso(Guid.CreateVersion7(), "Segunda", 1, "PROVA");
        Conferir([RetiradaEtapa(retirada)], [], [retirada, mantida], Dados(ComEtapa(mantida)), [], [mantida]).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_EtapaIniciadaRetirada_RecusaNoPonteiro()
    {
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, "PROVA");
        Conferir([RetiradaEtapa(etapa)], [], [etapa], Dados(ComEtapa(etapa)), [], [])
            .Select(e => (e.Error.Code, e.Field, e.Error.Message)).Should().Equal(
                (FaseCronogramaErrorCodes.EtapaIniciadaNaoSaiDoCronograma, "/etapas/0", "A etapa 'Primeira' já começou e por isso não pode sair do cronograma."));
    }

    [Fact]
    public void Conferir_FaseEEtapaIniciadasRetiradas_RecusaFasePrimeiro()
    {
        FaseCronograma fase = Fase(1, "PROVA");
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, fase.Codigo);
        FasesIniciadas iniciadas = new([KeyValuePair.Create(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)],
            etapas: [new EtapaIniciada(etapa.Id, etapa.Nome, true)]);
        Conferir([RetiradaEtapa(etapa), RetiradaFase(fase)], [fase], [etapa], Dados(iniciadas), [], [])
            .Select(e => (e.Error.Code, e.Field)).Should().Equal(
                (FaseCronogramaErrorCodes.FaseIniciadaNaoSaiDoCronograma, "/cronograma/fases/0"),
                (FaseCronogramaErrorCodes.EtapaIniciadaNaoSaiDoCronograma, "/etapas/0"));
    }

    [Fact]
    public void Conferir_FaseRetiradaEmVersaoAnterior_NaoRecusa()
    {
        FaseCronograma anterior = Fase(1, "PROVA");
        Conferir([], [], [], Dados(Iniciadas(anterior)), [], []).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseComItemEmitidoSemInicioRegistrado_Recusa()
    {
        ProdutoDaFase produto = Preliminar("RESULTADO_PROVA");
        FaseCronograma fase = Fase(1, "PROVA", produtos: produto);
        Conferir([RetiradaFase(fase)], [fase], [], Dados(Iniciadas(), Item(fase, produto)), [], [])
            .Select(e => (e.Error.Code, e.Field)).Should().Equal((FaseCronogramaErrorCodes.FaseIniciadaNaoSaiDoCronograma, "/cronograma/fases/0"));
    }

    [Fact]
    public void Conferir_EtapaComItemEmitidoSemInicioRegistrado_Recusa()
    {
        ProdutoDaEtapa produto = ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar);
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, "PROVA", produto);
        Conferir([RetiradaEtapa(etapa)], [], [etapa], Dados(Iniciadas(), IdentidadeDoItemDoEdital.DaEtapa(etapa, produto)), [], [])
            .Select(e => (e.Error.Code, e.Field)).Should().Equal((FaseCronogramaErrorCodes.EtapaIniciadaNaoSaiDoCronograma, "/etapas/0"));
    }

    [Fact]
    public void Conferir_EtapaComItemDeOutraEtapa_NaoRecusa()
    {
        ProdutoDaEtapa produto = ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar);
        EtapaProcesso retirada = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, "PROVA", produto);
        EtapaProcesso outra = EtapaComPeso(Guid.CreateVersion7(), "Segunda", 1, "PROVA", produto);
        Conferir([RetiradaEtapa(retirada)], [], [retirada, outra], Dados(Iniciadas(), IdentidadeDoItemDoEdital.DaEtapa(outra, produto)), [], [outra])
            .Should().BeEmpty();
    }

    [Fact]
    public void Conferir_RetiradaSemAlteracaoCorrespondente_NaoRecusa()
    {
        FaseCronograma fase = Fase(1, "PROVA");
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, fase.Codigo);
        FasesIniciadas iniciadas = new([KeyValuePair.Create(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)],
            etapas: [new EtapaIniciada(etapa.Id, etapa.Nome, true)]);
        Conferir([], [fase], [etapa], Dados(iniciadas), [], []).Should().BeEmpty();
    }

    [Fact(DisplayName = "Fase com chamada publicada não sai do cronograma, mesmo sem ter começado")]
    public void Conferir_FaseComChamadaNaoIniciadaRetirada_Recusa()
    {
        FaseCronograma fase = Fase(1, "PROVA");
        Conferir([RetiradaFase(fase)], [fase], [], Dados(ComChamada(fase)), [], [])
            .Select(e => (e.Error.Code, e.Field)).Should().Equal((FaseCronogramaErrorCodes.FaseIniciadaNaoSaiDoCronograma, "/cronograma/fases/0"));
    }

    [Fact(DisplayName = "Fase com chamada publicada não se troca por outra do mesmo tipo")]
    public void Conferir_FaseComChamadaTrocadaPorOutraDoMesmoTipo_Recusa()
    {
        FaseCronograma fase = Fase(1, "PROVA");
        Conferir([RetiradaFase(fase)], [fase], [], Dados(ComChamada(fase)), [OutraDoMesmoTipo(fase)], [])
            .Should().ContainSingle().Which.Error.Code.Should().Be(FaseCronogramaErrorCodes.FaseIniciadaNaoSaiDoCronograma);
    }

    private static FaseCronograma OutraDoMesmoTipo(FaseCronograma fase) =>
        FaseCronograma.Criar(ChaveDe("OUTRA"),
            OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao),
            new DecisoesDeCronogramaDaFase(fase.Ordem, Inicio: fase.Inicio, Fim: fase.Fim, UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
            bancasRequeridas: []).Value!;

    private static FasesIniciadas ComChamada(FaseCronograma fase) => new([], chavesComChamada: [fase.Chave.Valor]);

    private static FasesIniciadas ComEtapa(EtapaProcesso etapa) => new([], etapas: [new EtapaIniciada(etapa.Id, etapa.Nome, true)]);

    private static AlteracoesDoDocumento.Alteracao RetiradaFase(FaseCronograma fase) =>
        new("/cronograma/fases", fase.Chave.Valor, null, "/cronograma/fases/0", TipoDaAlteracao.ParteRetirada);

    private static AlteracoesDoDocumento.Alteracao RetiradaBanca(FaseCronograma fase) =>
        new("/cronograma/fases", fase.Chave.Valor, "bancasRequeridas", "/cronograma/fases/0/bancasRequeridas/0", TipoDaAlteracao.ParteRetirada);

    private static AlteracoesDoDocumento.Alteracao RetiradaEtapa(EtapaProcesso etapa) =>
        new("/etapas", etapa.Chave.Valor, null, "/etapas/0", TipoDaAlteracao.ParteRetirada);

    private static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento.Alteracao[] alteracoes, FaseCronograma[] fasesDaBase,
        EtapaProcesso[] etapasDaBase, DadosDaExecucao dados, FaseCronograma[] fases, EtapaProcesso[] etapas) =>
        ConferenciaDoCronogramaRetificado.Conferir(new(alteracoes), new AndamentoDasFases(fasesDaBase, etapasDaBase, dados), fases, etapas);
}
