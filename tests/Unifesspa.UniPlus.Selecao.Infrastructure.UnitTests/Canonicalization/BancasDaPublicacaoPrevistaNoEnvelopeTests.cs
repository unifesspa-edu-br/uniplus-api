namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using static Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization.ApoioDasBancasCitadasNoEnvelope;

public sealed class BancasDaPublicacaoPrevistaNoEnvelopeTests
{
    private static readonly Guid IdDaResponsavel = new("11111111-1111-4111-8111-111111111111");
    private static readonly Guid IdDaPrimeira = new("22222222-2222-4222-8222-222222222222");
    private static readonly Guid IdDaSegunda = new("33333333-3333-4333-8333-333333333333");
    private static readonly string[] ChavesNovas = ["bancaResponsavelChave", "bancaResponsavelId", "bancasQuePublicam"];

    [Fact]
    public void PublicacaoDaFase_ComResponsavelELista_VoltaIgualPeloEnvelope()
    {
        JsonObject fase = Fase([ProdutoDeFase("resp", IdDaResponsavel, ("a", IdDaPrimeira), ("b", IdDaSegunda))]);

        ProdutoDaFase lido = LerDaFase(new(), fase);

        (lido.BancaResponsavelChave, lido.BancaResponsavelId).Should().Be(("resp", IdDaResponsavel));
        lido.BancasQuePublicam.Select(banca => (banca.Chave.Valor, banca.BancaId, banca.Posicao))
            .Should().Equal(("a", IdDaPrimeira, 1), ("b", IdDaSegunda, 2));
    }

    [Fact]
    public void PublicacaoDaEtapa_ComResponsavelELista_VoltaIgualPeloEnvelope()
    {
        JsonObject etapas = Etapas([ProdutoDeEtapa("resp", IdDaResponsavel, ("b", IdDaSegunda), ("a", IdDaPrimeira))]);

        ProdutoDaEtapa lido = LerDaEtapa(new(), etapas);

        (lido.BancaResponsavelChave, lido.BancaResponsavelId).Should().Be(("resp", IdDaResponsavel));
        lido.BancasQuePublicam.Select(banca => banca.Chave.Valor).Should().Equal("b", "a");
    }

    [Fact]
    public void Publicacao_SemBancaCitada_EscreveNuloEListaVaziaExplicitos()
    {
        JsonObject produto = Fase([ProdutoDeFase(null, null)])["publicacoesPrevistas"]![0]!.AsObject();

        (produto["bancaResponsavelChave"], produto["bancaResponsavelId"]).Should().Be((null, null));
        produto["bancasQuePublicam"]!.AsArray().Should().BeEmpty();
        ProdutoDaFase lido = LerDaFase(new(), Fase([ProdutoDeFase(null, null)]));
        (lido.BancaResponsavelChave, lido.BancaResponsavelId).Should().Be((null, null));
        lido.BancasQuePublicam.Should().BeEmpty();
    }

    [Fact]
    public void Publicacao_BancaRetirada_GuardaAChaveEAnulaOIdentificador()
    {
        JsonObject fase = Fase([ProdutoDeFase("resp", null, ("a", null))]);
        JsonObject produto = fase["publicacoesPrevistas"]![0]!.AsObject();
        produto["bancaResponsavelId"].Should().BeNull();
        produto["bancasQuePublicam"]![0]!["id"].Should().BeNull();

        LeitorEnvelope leitor = new();
        ProdutoDaFase lido = LerDaFase(leitor, fase);

        leitor.Falhou.Should().BeFalse();
        (lido.BancaResponsavelChave, lido.BancaResponsavelId).Should().Be(("resp", null));
        (lido.BancasQuePublicam.Single().Chave.Valor, lido.BancasQuePublicam.Single().BancaId).Should().Be(("a", null));
    }

    [Fact]
    public void Publicacao_ComOuSemIdentificador_MudaOResumoDoEnvelope()
    {
        string comId = Hash(Fase([ProdutoDeFase("resp", IdDaResponsavel)]));
        JsonObject semId = Fase([ProdutoDeFase("resp", null)]);
        JsonObject semIdOutraVez = semId.DeepClone().AsObject();

        Hash(semId).Should().NotBe(comId).And.Be(Hash(semIdOutraVez));
    }

    [Fact]
    public void Publicacao_ListaEmOutraOrdem_MudaOResumoDoEnvelope()
    {
        string umaOrdem = Hash(Fase([ProdutoDeFase(null, null, ("a", null), ("b", null))]));
        string outra = Hash(Fase([ProdutoDeFase(null, null, ("b", null), ("a", null))]));

        outra.Should().NotBe(umaOrdem);
    }

    [Theory]
    [InlineData("bancaResponsavelChave")]
    [InlineData("bancaResponsavelId")]
    [InlineData("bancasQuePublicam")]
    public void PublicacaoDaFase_ChaveAusenteNaVersaoAtual_EhMalformada(string chave)
    {
        JsonObject fase = Fase([ProdutoDeFase(null, null)]);
        fase["publicacoesPrevistas"]![0]!.AsObject().Remove(chave);
        LeitorEnvelope leitor = new();

        LeituraDoCronograma.LerProdutosDaFase(leitor, fase, "fase");

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave).And.Contain("está ausente");
    }

    [Theory]
    [InlineData("bancaResponsavelChave")]
    [InlineData("bancaResponsavelId")]
    [InlineData("bancasQuePublicam")]
    public void PublicacaoDaEtapa_ChaveAusenteNaVersaoAtual_EhMalformada(string chave)
    {
        JsonObject etapas = Etapas([ProdutoDeEtapa(null, null)]);
        etapas["etapas"]![0]!["publicacoesPrevistas"]![0]!.AsObject().Remove(chave);
        LeitorEnvelope leitor = new();

        LeituraDasEtapas.LerEtapas(leitor, etapas);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave).And.Contain("está ausente");
    }

    [Theory]
    [InlineData("bancaResponsavelChave")]
    [InlineData("bancaResponsavelId")]
    [InlineData("bancasQuePublicam")]
    public void PublicacaoDaFase_ChaveNaVersaoAnterior_EhMalformada(string chave)
    {
        JsonObject fase = Fase([ProdutoDeFase(null, null)]);
        JsonObject produto = fase["publicacoesPrevistas"]![0]!.AsObject();
        ChavesNovas.Where(outra => outra != chave).ToList().ForEach(outra => produto.Remove(outra));
        LeitorEnvelope leitor = new("0.0.59");

        LeituraDoCronograma.LerProdutosDaFase(leitor, fase, "fase");

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave).And.Contain("não pertence a esta versão");
    }

    [Fact]
    public void PublicacaoDaEtapa_ChaveNaVersaoAnterior_EhMalformada()
    {
        JsonObject etapas = Etapas([ProdutoDeEtapa(null, null)]);
        EnvelopeDaVersaoAtualComDeclaracoesOpcionaisNulas.RetirarAsChavesNovasDaEtapa(etapas["etapas"]![0]!.AsObject());
        etapas["etapas"]![0]!["publicacoesPrevistas"]![0]!["bancaResponsavelChave"] = null;
        LeitorEnvelope leitor = new("0.0.59");

        LeituraDasEtapas.LerEtapas(leitor, etapas);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("bancaResponsavelChave").And.Contain("não pertence a esta versão");
    }

    [Fact]
    public void Publicacao_VersaoAnteriorSemAsChaves_LeSemBancaCitada()
    {
        JsonObject fase = Fase([ProdutoDeFase("resp", IdDaResponsavel, ("a", IdDaPrimeira))]);
        JsonObject produto = fase["publicacoesPrevistas"]![0]!.AsObject();
        ChavesNovas.ToList().ForEach(chave => produto.Remove(chave));
        LeitorEnvelope leitor = new("0.0.59");

        ProdutoDaFase lido = LeituraDoCronograma.LerProdutosDaFase(leitor, fase, "fase").Single();

        leitor.Falhou.Should().BeFalse();
        (lido.BancaResponsavelChave, lido.BancaResponsavelId).Should().Be((null, null));
        lido.BancasQuePublicam.Should().BeEmpty();
    }

    [Fact]
    public void Publicacao_IdentificadorDaResponsavelSemChave_EhMalformada()
    {
        JsonObject fase = Fase([ProdutoDeFase(null, null)]);
        fase["publicacoesPrevistas"]![0]!["bancaResponsavelId"] = IdDaResponsavel.ToString();

        Recusada(fase).Should().Contain("bancaResponsavelId");
    }

    [Theory]
    [InlineData("Banca")]
    [InlineData("1banca")]
    [InlineData("")]
    public void Publicacao_ChaveDaResponsavelForaDoFormato_EhMalformada(string chave)
    {
        JsonObject fase = Fase([ProdutoDeFase("resp", null)]);
        fase["publicacoesPrevistas"]![0]!["bancaResponsavelChave"] = chave;

        Recusada(fase).Should().Contain("bancaResponsavelChave");
    }

    [Fact]
    public void Publicacao_ChaveRepetidaNaLista_EhMalformada()
    {
        JsonObject fase = Fase([ProdutoDeFase(null, null, ("a", null), ("b", null))]);
        fase["publicacoesPrevistas"]![0]!["bancasQuePublicam"]![1]!["chave"] = "a";

        Recusada(fase).Should().Contain("bancasQuePublicam").And.Contain("mais de uma vez");
    }

    [Theory]
    [InlineData("id")]
    [InlineData("chave")]
    public void Publicacao_ItemDaListaSemUmaDasChaves_EhMalformada(string chave)
    {
        JsonObject fase = Fase([ProdutoDeFase(null, null, ("a", null))]);
        fase["publicacoesPrevistas"]![0]!["bancasQuePublicam"]![0]!.AsObject().Remove(chave);

        Recusada(fase).Should().Contain(chave).And.Contain("está ausente");
    }

    [Fact]
    public void Publicacao_IdentificadorForaDoFormatoCanonico_EhMalformada()
    {
        JsonObject fase = Fase([ProdutoDeFase(null, null, ("a", null))]);
        fase["publicacoesPrevistas"]![0]!["bancasQuePublicam"]![0]!["id"] = IdDaPrimeira.ToString("N");

        Recusada(fase).Should().Contain("bancasQuePublicam[0].id");
    }

    private static string Recusada(JsonObject fase)
    {
        LeitorEnvelope leitor = new();
        LeituraDoCronograma.LerProdutosDaFase(leitor, fase, "fase");
        leitor.Falhou.Should().BeTrue();

        return leitor.Erro.Message;
    }

    private static ProdutoDaFase LerDaFase(LeitorEnvelope leitor, JsonObject fase)
    {
        ProdutoDaFase produto = LeituraDoCronograma.LerProdutosDaFase(leitor, fase, "fase").Single();
        leitor.Falhou.Should().BeFalse();

        return produto;
    }

    private static ProdutoDaEtapa LerDaEtapa(LeitorEnvelope leitor, JsonObject etapas)
    {
        ProdutoDaEtapa produto = LeituraDasEtapas.LerEtapas(leitor, etapas).Single().Produtos.Single();
        leitor.Falhou.Should().BeFalse();

        return produto;
    }
}
