namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using static Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization.ApoioDasBancasCitadasNoEnvelope;

public sealed class ConferenciaDaBancaNoEnvelopeTests
{
    private static readonly Guid OrigemDaAmpla = new("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa");
    private static readonly Guid OrigemDaCota = new("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb");

    [Fact]
    public void BancaDaFase_ComFiltroEItens_VoltaIgualPeloEnvelope()
    {
        BancaRequerida banca = BancaRequerida.Criar(Chave(), Tipo(), []);
        Declarar(banca.DeclararModalidades, banca.DeclararItensDeConferencia);

        BancaRequerida lida = LerDaFase(Fase([], banca));

        ConferirFiltroEItens(lida.FiltroDeModalidadesDeclarado, lida.ModalidadesDaConvocacao, lida.ItensDeConferencia);
    }

    [Fact]
    public void BancaDaEtapa_ComFiltroEItens_VoltaIgualPeloEnvelope()
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(Chave(), Tipo());
        Declarar(banca.DeclararModalidades, banca.DeclararItensDeConferencia);

        BancaDaEtapa lida = LeituraDasEtapas.LerEtapas(new(), Etapas([], banca)).Single().Bancas.Single();

        ConferirFiltroEItens(lida.FiltroDeModalidadesDeclarado, lida.ModalidadesDaConvocacao, lida.ItensDeConferencia);
    }

    [Fact]
    public void Banca_SemDeclarar_EscreveMarcaFalsaEListasVazias()
    {
        JsonObject banca = Fase([], BancaRequerida.Criar(Chave(), Tipo(), []))["bancasRequeridas"]![0]!.AsObject();

        banca["filtroDeModalidadesDeclarado"]!.GetValue<bool>().Should().BeFalse();
        banca["modalidadesDaConvocacao"]!.AsArray().Should().BeEmpty();
        banca["itensDeConferencia"]!.AsArray().Should().BeEmpty();
    }

    [Fact]
    public void Banca_FiltroDeclaradoEVazio_VoltaDeclaradoSemModalidades()
    {
        BancaRequerida banca = BancaRequerida.Criar(Chave(), Tipo(), []);
        banca.DeclararModalidades([]);

        BancaRequerida lida = LerDaFase(Fase([], banca));

        lida.FiltroDeModalidadesDeclarado.Should().BeTrue();
        lida.ModalidadesDaConvocacao.Should().BeEmpty();
    }

    [Fact]
    public void Banca_ItemSemFiltro_VoltaSemDeclararFiltro()
    {
        BancaRequerida banca = BancaRequerida.Criar(Chave(), Tipo(), []);
        banca.DeclararItensDeConferencia([ItemDeConferencia.Criar(Chave("item"), "Texto do item", 1)]);

        ItemDeConferencia item = LerDaFase(Fase([], banca)).ItensDeConferencia.Single();

        item.FiltroDeModalidadesDeclarado.Should().BeFalse();
        item.ModalidadesDaConvocacao.Should().BeEmpty();
    }

    [Fact]
    public void Banca_ModalidadeEmOutroCodigo_MudaOResumoDoEnvelope()
    {
        JsonObject fase = Fase([], ComFiltro("AC"));

        Hash(Fase([], ComFiltro("PPI"))).Should().NotBe(Hash(fase));
    }

    [Theory]
    [InlineData("filtroDeModalidadesDeclarado")]
    [InlineData("modalidadesDaConvocacao")]
    [InlineData("itensDeConferencia")]
    public void BancaDaFase_ChaveAusenteNaVersaoAtual_EhMalformada(string chave)
    {
        JsonObject fase = Fase([], BancaRequerida.Criar(Chave(), Tipo(), []));
        fase["bancasRequeridas"]![0]!.AsObject().Remove(chave);
        LeitorEnvelope leitor = new();

        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase");

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave).And.Contain("está ausente");
    }

    [Theory]
    [InlineData("filtroDeModalidadesDeclarado")]
    [InlineData("modalidadesDaConvocacao")]
    [InlineData("itensDeConferencia")]
    public void BancaDaFase_ChaveNaVersaoAnterior_EhMalformada(string chave)
    {
        JsonObject fase = Fase([], BancaRequerida.Criar(Chave(), Tipo(), []));
        JsonObject banca = fase["bancasRequeridas"]![0]!.AsObject();
        SemAsChavesDaVersaoAtual(banca, chave);
        LeitorEnvelope leitor = new("0.0.59");

        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase");

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave).And.Contain("não pertence a esta versão");
    }

    [Fact]
    public void BancaDaEtapa_ChaveNaVersaoAnterior_EhMalformada()
    {
        JsonObject etapas = Etapas([], BancaDaEtapa.Criar(Chave(), Tipo()));
        EnvelopeDaVersaoAtualComDeclaracoesOpcionaisNulas.RetirarAsChavesNovasDaEtapa(etapas["etapas"]![0]!.AsObject());
        etapas["etapas"]![0]!["bancas"]![0]!["itensDeConferencia"] = new JsonArray();
        SemAsChavesDaVersaoAtual(etapas["etapas"]![0]!["bancas"]![0]!.AsObject(), "itensDeConferencia");
        LeitorEnvelope leitor = new("0.0.59");

        LeituraDasEtapas.LerEtapas(leitor, etapas);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("itensDeConferencia").And.Contain("não pertence a esta versão");
    }

    [Fact]
    public void Banca_VersaoAnteriorSemAsChaves_LeSemDeclaracao()
    {
        JsonObject fase = Fase([], ComFiltro("AC"));
        SemAsChavesDaVersaoAtual(fase["bancasRequeridas"]![0]!.AsObject(), null);
        LeitorEnvelope leitor = new("0.0.59");

        BancaRequerida lida = LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase").Bancas.Single();

        leitor.Falhou.Should().BeFalse();
        lida.FiltroDeModalidadesDeclarado.Should().BeFalse();
        lida.ModalidadesDaConvocacao.Should().BeEmpty();
        lida.ItensDeConferencia.Should().BeEmpty();
    }

    [Fact]
    public void Banca_ListaDeModalidadesSemAMarca_EhMalformada() =>
        RecusadaNaBanca(banca => banca["modalidadesDaConvocacao"] = new JsonArray(Modalidade("AC", OrigemDaAmpla))).Should().Contain("modalidadesDaConvocacao");

    [Fact]
    public void Banca_ModalidadesForaDeOrdem_EhMalformada() =>
        RecusadaNaBanca(banca => ComModalidades(banca, Modalidade("PPI", OrigemDaCota), Modalidade("AC", OrigemDaAmpla))).Should().Contain("em ordem, sem repetição");

    [Fact]
    public void Banca_ModalidadeRepetida_EhMalformada() =>
        RecusadaNaBanca(banca => ComModalidades(banca, Modalidade("AC", OrigemDaAmpla), Modalidade("AC", OrigemDaCota))).Should().Contain("em ordem, sem repetição");

    [Theory]
    [InlineData("codigo")]
    [InlineData("origemId")]
    public void Banca_ModalidadeSemUmaDasChaves_EhMalformada(string chave) =>
        RecusadaNaBanca(banca =>
        {
            ComModalidades(banca, Modalidade("AC", OrigemDaAmpla));
            banca["modalidadesDaConvocacao"]![0]!.AsObject().Remove(chave);
        }).Should().Contain(chave).And.Contain("está ausente");

    [Fact]
    public void Banca_OrigemDaModalidadeForaDoFormato_EhMalformada() =>
        RecusadaNaBanca(banca =>
        {
            ComModalidades(banca, Modalidade("AC", OrigemDaAmpla));
            banca["modalidadesDaConvocacao"]![0]!["origemId"] = "nao-e-um-identificador";
        }).Should().Contain("modalidadesDaConvocacao[0].origemId");

    [Fact]
    public void Banca_ItemComChaveRepetida_EhMalformada() =>
        RecusadaNaBanca(banca => banca["itensDeConferencia"] = new JsonArray(Item("a", "Um"), Item("a", "Dois"))).Should().Contain("itensDeConferencia").And.Contain("mais de uma vez");

    [Fact]
    public void Banca_ItemSemTexto_EhMalformada() =>
        RecusadaNaBanca(banca => banca["itensDeConferencia"] = new JsonArray(Item("a", " "))).Should().Contain("itensDeConferencia[0].texto");

    [Fact]
    public void Banca_ItemComTextoAcimaDoLimite_EhMalformada() =>
        RecusadaNaBanca(banca => banca["itensDeConferencia"] = new JsonArray(Item("a", new string('x', 501)))).Should().Contain("500");

    [Fact]
    public void Banca_ItemComChaveForaDoFormato_EhMalformada() =>
        RecusadaNaBanca(banca => banca["itensDeConferencia"] = new JsonArray(Item("Chave Ruim", "Texto"))).Should().Contain("itensDeConferencia[0].chave");

    [Theory]
    [InlineData("chave")]
    [InlineData("texto")]
    [InlineData("filtroDeModalidadesDeclarado")]
    [InlineData("modalidadesDaConvocacao")]
    public void Banca_ItemSemUmaDasChaves_EhMalformada(string chave) =>
        RecusadaNaBanca(banca =>
        {
            banca["itensDeConferencia"] = new JsonArray(Item("a", "Texto"));
            banca["itensDeConferencia"]![0]!.AsObject().Remove(chave);
        }).Should().Contain(chave).And.Contain("está ausente");

    [Fact]
    public void Banca_ItemComListaDeModalidadesSemAMarca_EhMalformada() =>
        RecusadaNaBanca(banca =>
        {
            JsonObject item = Item("a", "Texto");
            item["modalidadesDaConvocacao"] = new JsonArray(Modalidade("AC", OrigemDaAmpla));
            banca["itensDeConferencia"] = new JsonArray(item);
        }).Should().Contain("itensDeConferencia[0].modalidadesDaConvocacao");

    private static void Declarar(
        Action<IReadOnlyList<ModalidadeDaConvocacaoCopiada>> modalidades, Action<IReadOnlyList<ItemDeConferencia>> itens)
    {
        modalidades([ModalidadeDaConvocacaoCopiada.Criar("PPI", OrigemDaCota), ModalidadeDaConvocacaoCopiada.Criar("AC", OrigemDaAmpla)]);
        itens([
            ItemDeConferencia.Criar(Chave("segundo"), "Segundo item", 1, [ModalidadeDaConvocacaoCopiada.Criar("PPI", OrigemDaCota)]),
            ItemDeConferencia.Criar(Chave("primeiro"), "Primeiro item", 2, []),
            ItemDeConferencia.Criar(Chave("terceiro"), "Terceiro item", 3),
        ]);
    }

    private static void ConferirFiltroEItens(
        bool declarado, IReadOnlyCollection<ModalidadeDaConvocacaoCopiada> modalidades, IReadOnlyCollection<ItemDeConferencia> itens)
    {
        declarado.Should().BeTrue();
        modalidades.Select(modalidade => (modalidade.Codigo, modalidade.OrigemId)).Should().Equal(("AC", OrigemDaAmpla), ("PPI", OrigemDaCota));
        itens.OrderBy(item => item.Posicao).Select(item => (item.Chave.Valor, item.Texto, item.FiltroDeModalidadesDeclarado))
            .Should().Equal(("segundo", "Segundo item", true), ("primeiro", "Primeiro item", true), ("terceiro", "Terceiro item", false));
        itens.First(item => item.Chave.Valor == "segundo").ModalidadesDaConvocacao.Single().OrigemId.Should().Be(OrigemDaCota);
        itens.First(item => item.Chave.Valor == "primeiro").ModalidadesDaConvocacao.Should().BeEmpty();
    }

    private static BancaRequerida ComFiltro(string codigo)
    {
        BancaRequerida banca = BancaRequerida.Criar(Chave(), Tipo(), []);
        banca.DeclararModalidades([ModalidadeDaConvocacaoCopiada.Criar(codigo, OrigemDaAmpla)]);

        return banca;
    }

    private static BancaRequerida LerDaFase(JsonObject fase)
    {
        LeitorEnvelope leitor = new();
        BancaRequerida banca = LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase").Bancas.Single();
        leitor.Falhou.Should().BeFalse(leitor.Falhou ? leitor.Erro.Message : null);

        return banca;
    }

    private static string RecusadaNaBanca(Action<JsonObject> alterar)
    {
        JsonObject fase = Fase([], BancaRequerida.Criar(Chave(), Tipo(), []));
        alterar(fase["bancasRequeridas"]![0]!.AsObject());
        LeitorEnvelope leitor = new();
        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase");
        leitor.Falhou.Should().BeTrue();

        return leitor.Erro.Message;
    }

    private static void SemAsChavesDaVersaoAtual(JsonObject banca, string? manter)
    {
        foreach (string chave in ChavesDaBancaNoEnvelope.ChavesDaDistribuicao.Concat(SessaoELiberacaoDaBancaNoEnvelope.Chaves).Concat(ConferenciaDaBancaNoEnvelope.Chaves).Where(outra => outra != manter))
        {
            banca.Remove(chave);
        }
    }

    private static void ComModalidades(JsonObject alvo, params JsonObject[] modalidades)
    {
        alvo["filtroDeModalidadesDeclarado"] = true;
        alvo["modalidadesDaConvocacao"] = new JsonArray([.. modalidades]);
    }

    private static JsonObject Modalidade(string codigo, Guid origem) => new() { ["codigo"] = codigo, ["origemId"] = origem.ToString() };

    private static JsonObject Item(string chave, string texto) => new()
    {
        ["chave"] = chave, ["texto"] = texto, ["filtroDeModalidadesDeclarado"] = false, ["modalidadesDaConvocacao"] = new JsonArray(),
    };
}
