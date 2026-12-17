namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static FaseDaRetificacaoDeTeste;

public sealed class ConferenciaDosAssinantesDeItemExecutadoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_ItemDaFaseOuEtapaPublicado_RecusaUmaVezPorAto(bool naEtapa)
    {
        ProdutoDaFase produto = Preliminar("RESULTADO");
        FaseCronograma fase = Fase(1, "PROVA", produtos: [produto]);
        ProdutoDaEtapa produtoDaEtapa = ProdutoDaEtapa.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "entrevista", 1m, fase.Codigo, produtoDaEtapa);
        IdentidadeDoItemDoEdital publicado = naEtapa ? IdentidadeDoItemDoEdital.DaEtapa(etapa, produtoDaEtapa) : Item(fase, produto);
        AlteracoesDoDocumento.Alteracao alteracao = new("/cronograma/fases", fase.Chave.Valor, "assinantes/0", "/cronograma/fases/0/assinantes/0", TipoDaAlteracao.CampoAlterado);
        AndamentoDasFases andamento = new([fase], [etapa], Dados(Iniciadas(), [publicado]));
        FieldError recusa = ConferenciaDosAssinantesDeItemExecutado.Conferir(new([alteracao, alteracao]), andamento).Should().ContainSingle().Subject;
        recusa.Field.Should().Be("/cronograma/fases/0/assinantes");
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.ItemExecutadoComAssinaturaAlterada);
        recusa.Error.Message.Should().Be("A lista de assinantes não pode mudar porque o item do ato RESULTADO já foi publicado.");
    }
    [Fact]
    public void Conferir_ItemDeOutraFasePublicado_NaoRecusa()
    {
        ProdutoDaFase produto = Preliminar("RESULTADO");
        FaseCronograma fase = Fase(1, "PROVA", produtos: [produto]);
        FaseCronograma outra = Fase(2, "ANALISE", produtos: [produto]);
        AndamentoDasFases andamento = new([fase, outra], [], Dados(Iniciadas(), Item(outra, produto)));
        ConferenciaDosAssinantesDeItemExecutado.Conferir(new([Alteracao(fase)]), andamento).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, false, AndamentoDaFase.PorComecar)]
    [InlineData(true, false, AndamentoDaFase.EmAndamento)]
    [InlineData(true, true, AndamentoDaFase.Concluida)]
    public void Conferir_SemItemPublicadoEmCadaSituacaoDaFase_NaoRecusa(bool iniciada, bool encerrada, AndamentoDaFase situacao)
    {
        FaseCronograma fase = Fase(1, "PROVA", produtos: [Preliminar("RESULTADO")]);
        if (encerrada) fase = ComJanela(fase, Instante.AddDays(-5), Instante.AddDays(-1));
        AndamentoDasFases andamento = new([fase], [], Dados(iniciada ? Iniciadas(fase) : Iniciadas()));
        andamento.Da(fase).Should().Be(situacao);
        ConferenciaDosAssinantesDeItemExecutado.Conferir(new([Alteracao(fase)]), andamento).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_RetiradaComDuasDiferencasIguais_RecusaUmaVezPorItem()
    {
        ProdutoDaFase primeiro = Preliminar("PRIMEIRO");
        ProdutoDaFase segundo = Preliminar("SEGUNDO");
        FaseCronograma fase = Fase(1, "PROVA", produtos: [primeiro, segundo]);
        AlteracoesDoDocumento.Alteracao retirada = Alteracao(fase) with { Campo = "assinantes", Ponteiro = "/cronograma/fases/0/assinantes" };
        AndamentoDasFases andamento = new([fase], [], Dados(Iniciadas(), Item(fase, primeiro), Item(fase, segundo)));
        IReadOnlyList<FieldError> recusas = ConferenciaDosAssinantesDeItemExecutado.Conferir(new([retirada, retirada]), andamento);
        recusas.Should().HaveCount(2);
        recusas.Select(recusa => recusa.Error.Message).Should().Contain(mensagem => mensagem.Contains("PRIMEIRO"));
        recusas.Select(recusa => recusa.Error.Message).Should().Contain(mensagem => mensagem.Contains("SEGUNDO"));
    }

    [Fact]
    public void Conferir_MesmoAtoEmDoisPapeis_NaoRepeteMensagem()
    {
        ProdutoDaFase preliminar = Preliminar("RESULTADO");
        ProdutoDaFase definitivo = Definitivo("RESULTADO");
        FaseCronograma fase = Fase(1, "PROVA", produtos: [preliminar, definitivo]);
        AndamentoDasFases andamento = new([fase], [], Dados(Iniciadas(), Item(fase, preliminar), Item(fase, definitivo)));
        ConferenciaDosAssinantesDeItemExecutado.Conferir(new([Alteracao(fase)]), andamento).Should().ContainSingle();
    }

    [Fact]
    public void Conferir_FaseAusenteNaBase_IgnoraAlteracao()
    {
        FaseCronograma fase = Fase(1, "PROVA", produtos: [Preliminar("RESULTADO")]);
        AndamentoDasFases andamento = new([], [], Dados(Iniciadas()));
        ConferenciaDosAssinantesDeItemExecutado.Conferir(new([Alteracao(fase)]), andamento).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseProdutoEAssinantesAlterados_UsaIdentidadeDaBase()
    {
        ProdutoDaFase produto = Preliminar("ATO_BASE");
        FaseCronograma fase = Fase(1, "PROVA", produtos: [produto]);
        FaseCronograma alterada = Renomeada(fase, "OUTRA", 2, Preliminar("ATO_NOVO"));
        AlteracoesDoDocumento.Alteracao assinantes = Alteracao(alterada);
        AlteracoesDoDocumento.Alteracao codigo = assinantes with { Campo = "codigo", Ponteiro = "/cronograma/fases/0/codigo" };
        AlteracoesDoDocumento.Alteracao publicacao = assinantes with { Campo = "publicacoesPrevistas/0/atoCodigo", Ponteiro = "/cronograma/fases/0/publicacoesPrevistas/0/atoCodigo" };
        AndamentoDasFases andamento = new([fase], [], Dados(Iniciadas(), Item(fase, produto)));
        FieldError recusa = ConferenciaDosAssinantesDeItemExecutado.Conferir(new([codigo, publicacao, assinantes]), andamento).Should().ContainSingle().Subject;
        recusa.Error.Message.Should().Be("A lista de assinantes não pode mudar porque o item do ato ATO_BASE já foi publicado.");
        recusa.Field.Should().Be("/cronograma/fases/0/assinantes");
    }

    [Fact]
    public void Conferir_ItemPublicado_IdentificaFaseDaBaseNaRecusa()
    {
        ProdutoDaFase produto = Preliminar("RESULTADO");
        FaseCronograma fase = Fase(1, "PROVA", produtos: [produto]);
        FaseCronograma alterada = Renomeada(fase, "OUTRA", 2, produto);
        AndamentoDasFases andamento = new([fase], [], Dados(Iniciadas(), Item(fase, produto)));
        FieldError recusa = ConferenciaDosAssinantesDeItemExecutado.Conferir(new([Alteracao(alterada)]), andamento).Should().ContainSingle().Subject;
        recusa.Field.Should().EndWith("/assinantes");
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("fases", fase.Codigo));
    }

    private static AlteracoesDoDocumento.Alteracao Alteracao(FaseCronograma fase) =>
        new("/cronograma/fases", fase.Chave.Valor, "assinantes/0", "/cronograma/fases/0/assinantes/0", TipoDaAlteracao.CampoAlterado);
}
