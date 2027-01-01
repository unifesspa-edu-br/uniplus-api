namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static FaseDaRetificacaoDeTeste;

public sealed class AvisosDaFaseSemAssinantesTests
{
    [Fact]
    public void FaseSemAssinantesEAVersaoPublicadaComAssinantes_AvisaComNomeEQuantidade()
    {
        AssinantesAntesEDepois fase = new("resultado", "Resultado", ["conta_a", "conta_b"], []);
        AvisoConformidade aviso = AvisosDaFaseSemAssinantes.Das([fase], AndamentoSemItemPublicado()).Should().ContainSingle().Subject;
        aviso.Codigo.Should().Be(CodigosDeAvisoDeConformidade.FaseFicaSemAssinantes);
        aviso.Dimensao.Should().Be(DimensaoConformidade.Cronograma);
        aviso.Mensagem.Should()
            .Be("A fase 'Resultado' fica sem assinantes: a versão publicada tem 2. Sem assinantes, os documentos da fase e das etapas dela não podem ser emitidos. Para manter a lista, envie-a de novo no arquivo.");
    }

    [Fact]
    public void FaseQueContinuaComAlguem_NaoAvisa()
    {
        AssinantesAntesEDepois fase = new("resultado", "Resultado", ["conta_a"], ["conta_b"]);
        AvisosDaFaseSemAssinantes.Das([fase], AndamentoSemItemPublicado()).Should().BeEmpty();
    }

    [Fact]
    public void FaseQueJaNaoTinhaAssinantes_NaoAvisa()
    {
        AssinantesAntesEDepois fase = new("resultado", "Resultado", [], []);
        AvisosDaFaseSemAssinantes.Das([fase], AndamentoSemItemPublicado()).Should().BeEmpty();
    }

    [Fact]
    public void ItemDaFasePublicado_NaoAvisa()
    {
        ProdutoDaFase produto = Preliminar("RESULTADO");
        FaseCronograma fase = Fase(1, "resultado", produtos: [produto]);
        AssinantesAntesEDepois alterada = new(fase.Chave.Valor, fase.TipoFaseNome, ["conta_a"], []);
        AndamentoDasFases andamento = new([fase], [], Dados(Iniciadas(), Item(fase, produto)));
        AvisosDaFaseSemAssinantes.Das([alterada], andamento).Should().BeEmpty();
    }

    [Fact]
    public void ItemDaEtapaPublicado_NaoAvisa()
    {
        ProdutoDaFase produto = Preliminar("RESULTADO");
        FaseCronograma fase = Fase(1, "resultado", produtos: [produto]);
        ProdutoDaEtapa produtoDaEtapa = ProdutoDaEtapa.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "entrevista", 1m, fase.Codigo, produtoDaEtapa);
        AssinantesAntesEDepois alterada = new(fase.Chave.Valor, fase.TipoFaseNome, ["conta_a"], []);
        AndamentoDasFases andamento = new([fase], [etapa], Dados(Iniciadas(), IdentidadeDoItemDoEdital.DaEtapa(etapa, produtoDaEtapa)));
        AvisosDaFaseSemAssinantes.Das([alterada], andamento).Should().BeEmpty();
    }

    private static AndamentoDasFases AndamentoSemItemPublicado()
    {
        FaseCronograma fase = Fase(1, "resultado", produtos: [Preliminar("RESULTADO")]);
        return new([fase], [], Dados(Iniciadas()));
    }
}
