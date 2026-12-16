namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RetiradaDasBancasTests
{
    [Fact]
    public void RetirarBancas_NaFase_RenumeraPorTipoEPreservaAsMantidas()
    {
        BancaRequerida primeira = BancaDaFase("primeira", TipoDeBanca.Entrevista);
        BancaRequerida retirada = BancaDaFase("retirada", TipoDeBanca.Entrevista);
        BancaRequerida ultima = BancaDaFase("ultima", TipoDeBanca.Entrevista);
        BancaRequerida outroTipo = BancaDaFase("outro_tipo", TipoDeBanca.AnaliseDocumental);
        FaseCronograma fase = new ModeloDeFase("AVALIACAO", 1) { Bancas = [primeira, retirada, ultima, outroTipo] }.Criar();

        fase.RetirarBancas([retirada.Chave, Chave("ausente")]);

        fase.BancasRequeridas.Should().BeEquivalentTo([outroTipo, primeira, ultima], opcoes => opcoes.WithStrictOrdering());
        primeira.PosicaoNoTipo.Should().Be(1);
        ultima.PosicaoNoTipo.Should().Be(2);
        outroTipo.PosicaoNoTipo.Should().Be(1);
    }

    [Fact]
    public void RetirarBancas_NaEtapa_RenumeraPorTipoEPreservaAsMantidas()
    {
        BancaDaEtapa primeira = BancaDaEtapa("primeira", TipoDeBanca.Entrevista);
        BancaDaEtapa retirada = BancaDaEtapa("retirada", TipoDeBanca.Entrevista);
        BancaDaEtapa ultima = BancaDaEtapa("ultima", TipoDeBanca.Entrevista);
        BancaDaEtapa outroTipo = BancaDaEtapa("outro_tipo", TipoDeBanca.AnaliseDocumental);
        EtapaProcesso etapa = new ModeloDeEtapa("Avaliação") { Bancas = [primeira, retirada, ultima, outroTipo] }.Criar();

        etapa.RetirarBancas([retirada.Chave, Chave("ausente")]);

        etapa.Bancas.Should().BeEquivalentTo([outroTipo, primeira, ultima], opcoes => opcoes.WithStrictOrdering());
        primeira.PosicaoNoTipo.Should().Be(1);
        ultima.PosicaoNoTipo.Should().Be(2);
        outroTipo.PosicaoNoTipo.Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetirarBancas_AposConciliarProdutos_PreservaChavesESemIdentidade(bool naEtapa)
    {
        (FaseCronograma fase, EtapaProcesso etapa, string chave) = PartesComProdutos(naEtapa);
        Conciliar(fase, etapa);
        fase.Produtos.Single().BancaResponsavelId.Should().NotBeNull();
        etapa.Produtos.Single().BancaResponsavelId.Should().NotBeNull();
        if (naEtapa) etapa.RetirarBancas([Chave(chave)]);
        else fase.RetirarBancas([Chave(chave)]);
        Conciliar(fase, etapa);
        fase.Produtos.Single().BancaResponsavelChave.Should().Be(chave);
        etapa.Produtos.Single().BancaResponsavelChave.Should().Be(chave);
        fase.Produtos.Single().BancaResponsavelId.Should().BeNull();
        etapa.Produtos.Single().BancaResponsavelId.Should().BeNull();
    }

    private static (FaseCronograma Fase, EtapaProcesso Etapa, string Chave) PartesComProdutos(bool naEtapa)
    {
        BancaRequerida bancaDaFase = BancaDaFase("fase_banca", TipoDeBanca.Entrevista);
        BancaDaEtapa bancaDaEtapa = BancaDaEtapa("etapa_banca", TipoDeBanca.Entrevista);
        string chave = naEtapa ? bancaDaEtapa.Chave.Valor : bancaDaFase.Chave.Valor;
        ProdutoDaFase produtoDaFase = ProdutoDaFase.Criar("AVISO_FASE", null, chave);
        ProdutoDaEtapa produtoDaEtapa = ProdutoDaEtapa.Criar("AVISO_ETAPA", null, chave);
        FaseCronograma fase = new ModeloDeFase("AVALIACAO", 1) { Bancas = [bancaDaFase], Produtos = [produtoDaFase] }.Criar();
        EtapaProcesso etapa = new ModeloDeEtapa("Avaliação") { Bancas = [bancaDaEtapa], Produtos = [produtoDaEtapa] }.Criar();
        return (fase, etapa, chave);
    }

    private static void Conciliar(FaseCronograma fase, EtapaProcesso etapa) =>
        PlanoDasIdentidadesDasBancas.Conciliar([], [fase], [etapa], new ConferenciasDasBancasPorChave([]));

    private static BancaRequerida BancaDaFase(string chave, TipoDeBanca tipo) =>
        BancaRequerida.Criar(Chave(chave), TiposDeBancaCopiadosDeTeste.De(tipo), [], BancasDeTeste.Regra());

    private static BancaDaEtapa BancaDaEtapa(string chave, TipoDeBanca tipo) =>
        Unifesspa.UniPlus.Selecao.Domain.Entities.BancaDaEtapa.Criar(Chave(chave), TiposDeBancaCopiadosDeTeste.De(tipo), BancasDeTeste.Regra());

    private static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).Value;
}
