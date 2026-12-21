namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ListasDaIdentidadeDaBancaTests
{
    private static ItemDeConferencia Item(string chave, string texto = "Texto", int posicao = 1) =>
        ItemDeConferencia.Criar(ChaveLocal.Criar(chave).Value, texto, posicao);

    private static BancaRequerida BancaDaFase() => BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar("banca").Value);

    private static BancaDaEtapa BancaDaEtapa() => BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar("banca").Value);

    private static IdentidadeDaBanca ComItensForaDeOrdem()
    {
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(BancaDaFase());
        IdentidadesDasBancasDeTeste.PrepararItensForaDeOrdem(identidade);
        return identidade;
    }

    [Fact]
    public void ItensEDeclaracao_ListaInternaForaDeOrdem_SaemPelaPosicao()
    {
        IdentidadeDaBanca identidade = ComItensForaDeOrdem();
        identidade.ItensDeConferencia.Select(static item => item.Chave.Valor).Should().Equal("a", "b", "c");
        identidade.ComoDeclarada().Itens.Select(static item => item.Chave.Valor).Should().Equal("a", "b", "c");
    }

    [Fact]
    public void ConciliarDeclaracao_ListaInternaForaDeOrdem_PreservaPosicoesEIdentificadores()
    {
        IdentidadeDaBanca identidade = ComItensForaDeOrdem();
        (ChaveLocal Chave, int Posicao, Guid Id)[] anteriores = identidade.ItensDeConferencia.Select(static item => (item.Chave, item.Posicao, item.Id)).ToArray();
        identidade.ConciliarDeclaracao(identidade.ComoDeclarada());
        identidade.ItensDeConferencia.Select(static item => (item.Chave, item.Posicao, item.Id)).Should().Equal(anteriores);
    }

    [Fact]
    public void ConciliarItens_PreservaIdentificadoresAoEditarEReordenar()
    {
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(BancaDaFase());
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, [Item("a"), Item("b")]));
        Guid primeiro = identidade.ItensDeConferencia.First().Id;
        Guid segundo = identidade.ItensDeConferencia.Last().Id;
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, [Item("b", "Alterado"), Item("a")]));
        identidade.ItensDeConferencia.Select(item => (item.Id, item.Texto, item.Posicao)).Should().Equal(
            (segundo, "Alterado", 1), (primeiro, "Texto", 2));
    }

    [Fact]
    public void ConciliarItens_ReinclusaoCriaNovoIdentificador()
    {
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(BancaDaEtapa());
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, [Item("a")]));
        Guid anterior = identidade.ItensDeConferencia.Single().Id;
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, []));
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, [Item("a")]));
        identidade.ItensDeConferencia.Single().Id.Should().NotBe(anterior);
    }

    [Fact]
    public void ConciliarModalidades_MantemLinhaAtualizaOrigemEPosicaoERetiraAusentes()
    {
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(BancaDaFase());
        ModalidadeDaConvocacaoCopiada primeira = ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid());
        ModalidadeDaConvocacaoCopiada segunda = ModalidadeDaConvocacaoCopiada.Criar("PCD", Guid.NewGuid());
        identidade.ConciliarDeclaracao(new(identidade.Chave, [primeira, segunda], []));
        ModalidadeDaConvocacaoCopiada mantida = identidade.ModalidadesDaConvocacao.Last();
        Guid origem = Guid.NewGuid();
        identidade.ConciliarDeclaracao(new(identidade.Chave, [ModalidadeDaConvocacaoCopiada.Criar("PCD", origem)], []));
        identidade.ModalidadesDaConvocacao.Should().ContainSingle().Which.Should().BeSameAs(mantida);
        mantida.OrigemId.Should().Be(origem);
        mantida.Posicao.Should().Be(1);
    }

    [Fact]
    public void Modalidades_AusenteVaziaEPreenchidaPreservaDeclaracao()
    {
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(BancaDaFase());
        identidade.FiltroDeModalidadesDeclarado.Should().BeFalse();
        identidade.Filtro.Atende("AC").Should().BeFalse();
        identidade.ConciliarDeclaracao(new(identidade.Chave, [], []));
        identidade.FiltroDeModalidadesDeclarado.Should().BeTrue();
        identidade.Filtro.Atende("AC").Should().BeFalse();
        identidade.ConciliarDeclaracao(new(identidade.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid())], []));
        identidade.Filtro.Atende("AC").Should().BeTrue();
        identidade.Filtro.Atende("PCD").Should().BeFalse();
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, []));
        identidade.ModalidadesDaConvocacao.Should().BeEmpty();
        identidade.Filtro.Atende("PCD").Should().BeFalse();
    }

    [Fact]
    public void ConciliarDeclaracao_SubstituiERetiraTodosOsItens()
    {
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(BancaDaEtapa());
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, [Item("a")]));
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, [Item("b"), Item("a", "Novo")]));
        identidade.ItensDeConferencia.Select(static item => (item.Chave.Valor, item.Texto)).Should().Equal(("b", "Texto"), ("a", "Novo"));
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, []));
        identidade.ItensDeConferencia.Should().BeEmpty();
    }

    [Fact]
    public void ConciliarDeclaracao_CopiaListasDaEtapa_SemCompartilharAsLinhas()
    {
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(BancaDaEtapa());
        ItemDeConferencia item = Item("a");
        ModalidadeDaConvocacaoCopiada modalidade = ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid());
        identidade.ConciliarDeclaracao(new(identidade.Chave, [modalidade], [item]));
        identidade.ItensDeConferencia.Single().Should().NotBeSameAs(item);
        identidade.ModalidadesDaConvocacao.Single().Should().NotBeSameAs(modalidade);
        identidade.ConciliarDeclaracao(new(identidade.Chave, [], [Item("a", "Novo")]));
        item.Texto.Should().Be("Texto");
        modalidade.Codigo.Should().Be("AC");
    }

    [Fact]
    public void Planejar_CriaEAtualizaListasDaIdentidadeMantida()
    {
        BancaRequerida banca = BancaDaFase();
        ModalidadeDaConvocacaoCopiada modalidade = ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid());
        FaseCronograma fase = new ModeloDeFase("INSCRICAO", 1) { Bancas = [banca] }.Criar();
        IdentidadeDaBanca identidade = PlanoDasIdentidadesDasBancas.Planejar([], [fase], [], new([new(banca.Chave, [modalidade], [Item("a")])])).Entram.Single();
        Guid anterior = identidade.ItensDeConferencia.Single().Id;
        PlanoDasIdentidadesDasBancas.Planejar([identidade], [fase], [], new([new(banca.Chave, [modalidade], [Item("a", "Novo")])]));
        identidade.ItensDeConferencia.Single().Id.Should().Be(anterior);
        identidade.ItensDeConferencia.Single().Texto.Should().Be("Novo");
        identidade.ModalidadesDaConvocacao.Single().Codigo.Should().Be("AC");
    }
}
