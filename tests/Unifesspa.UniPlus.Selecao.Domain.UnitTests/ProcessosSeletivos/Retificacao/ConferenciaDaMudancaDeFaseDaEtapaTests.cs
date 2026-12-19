namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static FaseDaRetificacaoDeTeste;

public sealed class ConferenciaDaMudancaDeFaseDaEtapaTests
{
    [Fact]
    public void Conferir_EtapaIniciadaNaMesmaFase_NaoRecusa()
    {
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, "ORIGEM");
        FasesIniciadas iniciadas = new([], etapas: [new EtapaIniciada(etapa.Id, etapa.Nome, true)]);
        Conferir(etapa, [], Dados(iniciadas)).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_DestinoNovo_NaoRecusa()
    {
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, "DESTINO");
        Conferir(etapa, [], Dados(Iniciadas())).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_ItemEmitidoDaEtapa_Recusa()
    {
        ProdutoDaEtapa produto = ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar);
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, "DESTINO", produto);
        Conferir(etapa, [], Dados(Iniciadas(), IdentidadeDoItemDoEdital.DaEtapa(etapa, produto)))
            .Select(e => (e.Error.Code, e.Field, e.Error.Message)).Should().Equal(
                (FaseCronogramaErrorCodes.EtapaIniciadaNaoSaiDoCronograma, "/etapas/2/faseChave", "A etapa 'Primeira' já começou e por isso não pode mudar de fase."));
    }

    [Fact]
    public void Conferir_EtapaNaoIniciadaEmFaseFutura_NaoRecusa()
    {
        FaseCronograma destino = Fase(1, "DESTINO");
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, destino.Codigo);
        Conferir(etapa, [destino], Dados(Iniciadas())).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_EtapaIniciada_RecusaNoCampoDaMudanca()
    {
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, "DESTINO");
        FasesIniciadas iniciadas = new([], etapas: [new EtapaIniciada(etapa.Id, etapa.Nome, true)]);
        Conferir(etapa, [], Dados(iniciadas)).Select(e => (e.Error.Code, e.Field, e.Error.Message)).Should().Equal(
            (FaseCronogramaErrorCodes.EtapaIniciadaNaoSaiDoCronograma, "/etapas/2/faseChave", "A etapa 'Primeira' já começou e por isso não pode mudar de fase."));
    }

    [Theory]
    [InlineData(false, "A etapa não pode ir para uma fase que já está em andamento.")]
    [InlineData(true, "A etapa não pode ir para uma fase que já terminou.")]
    public void Conferir_DestinoIniciado_Recusa(bool terminou, string mensagem)
    {
        FaseCronograma destino = Fase(1, "DESTINO", (Instante.AddDays(-3), Instante.AddDays(terminou ? -1 : 1)));
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, destino.Codigo);
        Conferir(etapa, [destino], Dados(Iniciadas(destino))).Select(e => (e.Error.Code, e.Field, e.Error.Message)).Should().Equal(
            (RetificacaoErrorCodes.EtapaNovaEmFaseIniciada, "/etapas/2/faseChave", mensagem));
    }

    [Fact]
    public void Conferir_OrigemEDestinoIniciados_RecusaOrigemPrimeiro()
    {
        FaseCronograma destino = Fase(1, "DESTINO");
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Primeira", 1, destino.Codigo);
        FasesIniciadas iniciadas = new([KeyValuePair.Create(destino.TipoFaseOrigemId, destino.UnidadeResponsavel?.OrigemId)],
            etapas: [new EtapaIniciada(etapa.Id, etapa.Nome, true)]);
        Conferir(etapa, [destino], Dados(iniciadas)).Select(e => (e.Error.Code, e.Field, e.Error.Message)).Should().Equal(
            (FaseCronogramaErrorCodes.EtapaIniciadaNaoSaiDoCronograma, "/etapas/2/faseChave", "A etapa 'Primeira' já começou e por isso não pode mudar de fase."),
            (RetificacaoErrorCodes.EtapaNovaEmFaseIniciada, "/etapas/2/faseChave", "A etapa não pode ir para uma fase que já está em andamento."));
    }

    private static IEnumerable<Unifesspa.UniPlus.Kernel.Results.FieldError> Conferir(EtapaProcesso etapa, FaseCronograma[] fases, DadosDaExecucao dados) =>
        ConferenciaDaMudancaDeFaseDaEtapa.Conferir(new([new("/etapas", etapa.Chave.Valor, "faseChave", "/etapas/2/faseChave", TipoDaAlteracao.CampoAlterado)]),
            new AndamentoDasFases(fases, [EtapaComPeso(etapa.Id, etapa.Nome, 1, "ORIGEM")], dados), [etapa]);
}
