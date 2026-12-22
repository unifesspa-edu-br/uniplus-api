namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static FaseDaRetificacaoDeTeste;

public sealed class PublicacaoDoResultadoDaClassificacaoTests
{
    [Theory]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo)]
    public void Decide_ResultadoDeFaseComClassificacao_RetornaVerdadeiro(PapelDaPublicacaoPrevista papel)
    {
        ProdutoDaFase produto = ProdutoDaFase.Criar("RESULTADO", papel);
        FaseCronograma fase = ComTiposDeDecisao(Fase(1, "PROVA", produtos: [produto]), "CLASSIFICACAO");
        PublicacaoDoResultadoDaClassificacao.Decide(fase, produto).Should().BeTrue();
    }

    [Theory]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo)]
    public void Decide_ResultadoDeEtapaComClassificacao_RetornaVerdadeiro(PapelDaPublicacaoPrevista papel)
    {
        ProdutoDaEtapa produto = ProdutoDaEtapa.Criar("RESULTADO", papel);
        PublicacaoDoResultadoDaClassificacao.Decide(Etapa(produto, "CLASSIFICACAO"), produto).Should().BeTrue();
    }

    [Fact]
    public void Decide_ProdutoSemPapel_RetornaFalso()
    {
        ProdutoDaFase daFase = ProdutoDaFase.Criar("EDITAL", null);
        ProdutoDaEtapa daEtapa = ProdutoDaEtapa.Criar("EDITAL", null);
        FaseCronograma fase = ComTiposDeDecisao(Fase(1, "PROVA", produtos: [daFase]), "CLASSIFICACAO");
        PublicacaoDoResultadoDaClassificacao.Decide(fase, daFase).Should().BeFalse();
        PublicacaoDoResultadoDaClassificacao.Decide(Etapa(daEtapa, "CLASSIFICACAO"), daEtapa).Should().BeFalse();
    }

    [Fact]
    public void Decide_LugarSemClassificacao_RetornaFalso()
    {
        ProdutoDaFase daFase = Preliminar("RESULTADO");
        ProdutoDaEtapa daEtapa = ProdutoDaEtapa.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        FaseCronograma fase = Fase(1, "CLASSIFICACAO", produtos: [daFase]);
        PublicacaoDoResultadoDaClassificacao.Decide(fase, daFase).Should().BeFalse();
        PublicacaoDoResultadoDaClassificacao.Decide(Etapa(daEtapa), daEtapa).Should().BeFalse();
    }

    private static EtapaProcesso Etapa(ProdutoDaEtapa produto, params string[] tipos)
    {
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Prova objetiva", 1m, "PROVA", produto);
        etapa.DefinirTiposDeDecisao(tipos).IsSuccess.Should().BeTrue();
        return etapa;
    }

    [Theory]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo)]
    public void JaOcorreu_ResultadoDaFasePublicado_RetornaVerdadeiro(PapelDaPublicacaoPrevista papel)
    {
        ProdutoDaFase produto = ProdutoDaFase.Criar("RESULTADO", papel);
        FaseCronograma fase = ComTiposDeDecisao(Fase(1, "PROVA", produtos: [produto]), "CLASSIFICACAO");
        PublicacaoDoResultadoDaClassificacao.JaOcorreu(new([fase], [], Dados(Iniciadas(), Item(fase, produto)))).Should().BeTrue();
    }

    [Fact]
    public void JaOcorreu_ProdutoSemPapel_RetornaFalso()
    {
        ProdutoDaFase produto = ProdutoDaFase.Criar("EDITAL", null);
        FaseCronograma fase = ComTiposDeDecisao(Fase(1, "PROVA", produtos: [produto]), "CLASSIFICACAO");
        PublicacaoDoResultadoDaClassificacao.JaOcorreu(new([fase], [], Dados(Iniciadas(), Item(fase, produto)))).Should().BeFalse();
    }

    [Theory]
    [InlineData("CLASSIFICACAO")]
    [InlineData("PROVA")]
    public void JaOcorreu_FaseSemDecisaoDeClassificacao_RetornaFalso(string codigo)
    {
        ProdutoDaFase produto = Preliminar("RESULTADO");
        FaseCronograma fase = Fase(1, codigo, produtos: [produto]);
        PublicacaoDoResultadoDaClassificacao.JaOcorreu(new([fase], [], Dados(Iniciadas(), Item(fase, produto)))).Should().BeFalse();
    }

    [Fact]
    public void JaOcorreu_NadaPublicado_RetornaFalso()
    {
        FaseCronograma fase = ComTiposDeDecisao(Fase(1, "PROVA", produtos: [Preliminar("RESULTADO")]), "CLASSIFICACAO");
        PublicacaoDoResultadoDaClassificacao.JaOcorreu(new([fase], [], Dados(Iniciadas()))).Should().BeFalse();
    }

    [Fact]
    public void JaOcorreu_OutraDecisaoPublicada_RetornaFalso()
    {
        ProdutoDaFase produto = Preliminar("RESULTADO");
        FaseCronograma fase = ComTiposDeDecisao(Fase(1, "PROVA", produtos: [produto]), "ANALISE_DOCUMENTAL");
        PublicacaoDoResultadoDaClassificacao.JaOcorreu(new([fase], [], Dados(Iniciadas(), Item(fase, produto)))).Should().BeFalse();
    }

    [Fact]
    public void JaOcorreu_ResultadoDaEtapaPublicado_RetornaVerdadeiro()
    {
        ProdutoDaEtapa produto = ProdutoDaEtapa.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "prova", 1m, "PROVA", produto);
        etapa.DefinirTiposDeDecisao(["CLASSIFICACAO"]).IsSuccess.Should().BeTrue();
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital.DaEtapa(etapa, produto);
        PublicacaoDoResultadoDaClassificacao.JaOcorreu(new([], [etapa], Dados(Iniciadas(), item))).Should().BeTrue();
    }

    [Fact]
    public void JaOcorreu_MesmoAtoEmOutroLugar_RetornaFalso()
    {
        ProdutoDaFase produto = Preliminar("RESULTADO");
        FaseCronograma fase = ComTiposDeDecisao(Fase(1, "PROVA", produtos: [produto]), "CLASSIFICACAO");
        ProdutoDaFase outroProduto = Preliminar("RESULTADO");
        FaseCronograma outra = Fase(2, "OUTRA", produtos: [outroProduto]);
        PublicacaoDoResultadoDaClassificacao.JaOcorreu(new([fase, outra], [], Dados(Iniciadas(), Item(outra, outroProduto)))).Should().BeFalse();
    }
}
