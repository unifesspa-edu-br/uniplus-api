namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using static Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization.ApoioDasBancasCitadasNoEnvelope;

public sealed class CondicoesDosItensNoEnvelopeTests
{
    private const string Condicoes = """
        [[{"codigoDoDado":"TEXTO","operador":"IGUAL","valor":"z"},
          {"codigoDoDado":"INTEIRO","operador":"MAIOR_IGUAL","valor":42},
          {"codigoDoDado":"BOOLEANO","operador":"IGUAL","valor":true},
          {"codigoDoDado":"LISTA","operador":"ALGUM_DE","valor":["z","a"]}],
         [{"codigoDoDado":"OUTRO","operador":"NENHUM_DE","valor":[]}]]
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bancas_DosDoisLugares_PreservamTresEstadosEOrdem(bool etapa)
    {
        JsonObject documento = etapa ? Etapas([], BancaDaEtapa.Criar(Chave(), Tipo())) : Fase([], BancaRequerida.Criar(Chave(), Tipo(), []));
        JsonObject banca = Banca(documento, etapa);
        banca["itensDeConferencia"] = Itens();
        LeitorEnvelope leitor = new();
        IReadOnlyList<ItemDeConferencia> itens = Ler(leitor, documento, etapa);
        leitor.Falhou.Should().BeFalse();
        itens.Select(static item => item.CondicoesDeclaradas).Should().Equal(false, true, true);
        ItensDeConferenciaNoEnvelope.Escrever(banca, itens);
        ComparacoesSemContexto(banca["itensDeConferencia"]![2]!["condicoes"]!);
        banca["itensDeConferencia"]![0]!["condicoes"].Should().BeNull();
        banca["itensDeConferencia"]![1]!["condicoes"]!.AsArray().Should().BeEmpty();
    }

    // O limite vale para quem configura: a versão publicada com uma lista maior continua legível.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bancas_VersaoPublicadaComListaAcimaDoLimite_ContinuaSendoLida(bool etapa)
    {
        JsonObject documento = etapa ? Etapas([], BancaDaEtapa.Criar(Chave(), Tipo())) : Fase([], BancaRequerida.Criar(Chave(), Tipo(), []));
        Banca(documento, etapa)["itensDeConferencia"] = new JsonArray([.. Enumerable.Range(1, ItensDeConferenciaDaBanca.MaximoDeItens + 1)
            .Select(static numero => new JsonObject { ["chave"] = $"item_{numero}", ["texto"] = "Verificar.", ["condicoes"] = null })]);
        LeitorEnvelope leitor = new();

        IReadOnlyList<ItemDeConferencia> itens = Ler(leitor, documento, etapa);

        leitor.Falhou.Should().BeFalse();
        itens.Should().HaveCount(ItensDeConferenciaDaBanca.MaximoDeItens + 1);
    }

    [Fact]
    public void Item_SemCondicoesNaVersaoAtual_EhRecusado()
    {
        JsonObject banca = new() { ["itensDeConferencia"] = Itens() };
        banca["itensDeConferencia"]![0]!.AsObject().Remove("condicoes");
        LeitorEnvelope leitor = new();
        ItensDeConferenciaNoEnvelope.Ler(leitor, banca, "banca");
        leitor.Erro.Message.Should().Contain("condicoes").And.Contain("ausente");
    }

    [Fact]
    public void Item_ComCondicoesNaVersaoAnterior_EhRecusado()
    {
        JsonObject banca = new() { ["itensDeConferencia"] = Itens() };
        LeitorEnvelope leitor = new("0.0.59");
        ItensDeConferenciaNoEnvelope.Ler(leitor, banca, "banca");
        leitor.Erro.Message.Should().Contain("condicoes").And.Contain("não pertence");
    }

    [Theory]
    [InlineData("[[]]")]
    [InlineData("[[{\"codigoDoDado\":\"X\",\"operador\":\"IGUAL\",\"valor\":1.5}]]")]
    [InlineData("[[{\"codigoDoDado\":\"X\",\"operador\":\"ALGUM_DE\",\"valor\":[2]}]]")]
    public void Item_CondicoesMalformadas_EhRecusado(string condicoes)
    {
        JsonObject banca = new() { ["itensDeConferencia"] = Itens() };
        banca["itensDeConferencia"]![0]!["condicoes"] = JsonNode.Parse(condicoes);
        LeitorEnvelope leitor = new();
        ItensDeConferenciaNoEnvelope.Ler(leitor, banca, "banca");
        leitor.Falhou.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Itens_VersoesDoEnvelope_RespeitamDeclaracaoDeCondicoes(bool comCondicoes)
    {
        JsonObject banca = new() { ["itensDeConferencia"] = Itens() };
        if (!comCondicoes)
            foreach (JsonObject item in banca["itensDeConferencia"]!.AsArray().OfType<JsonObject>()) item.Remove("condicoes");

        LeitorEnvelope anterior = new("0.0.59");
        LeitorEnvelope sessenta = new("0.0.60");
        LeitorEnvelope sessentaEUm = new("0.0.61");
        IReadOnlyList<ItemDeConferencia> antigos = ItensDeConferenciaNoEnvelope.Ler(anterior, banca, "banca");
        IReadOnlyList<ItemDeConferencia> lidos = ItensDeConferenciaNoEnvelope.Ler(sessenta, banca, "banca");
        IReadOnlyList<ItemDeConferencia> lidosAtuais = ItensDeConferenciaNoEnvelope.Ler(sessentaEUm, banca, "banca");

        ConferirItens(comCondicoes, anterior, sessenta, sessentaEUm, antigos, lidos, lidosAtuais);
    }

    private static void ConferirItens(bool comCondicoes, LeitorEnvelope anterior, LeitorEnvelope sessenta, LeitorEnvelope sessentaEUm,
        IReadOnlyList<ItemDeConferencia> antigos, IReadOnlyList<ItemDeConferencia> lidos, IReadOnlyList<ItemDeConferencia> lidosAtuais)
    {
        anterior.Falhou.Should().Be(comCondicoes);
        sessenta.Falhou.Should().Be(!comCondicoes);
        sessentaEUm.Falhou.Should().Be(sessenta.Falhou);
        if (comCondicoes)
        {
            lidos.Select(static item => item.CondicoesDeclaradas).Should().Equal(false, true, true);
            anterior.Erro.Message.Should().Contain("condicoes").And.Contain("não pertence");
            CompararItens(lidos, lidosAtuais);
            return;
        }

        antigos.Select(static item => item.CondicoesDeclaradas).Should().Equal(false, false, false);
        sessenta.Erro.Message.Should().Contain("condicoes");
        sessentaEUm.Erro.Message.Should().Be(sessenta.Erro.Message);
    }

    private static void CompararItens(IReadOnlyList<ItemDeConferencia> lidos, IReadOnlyList<ItemDeConferencia> atuais)
    {
        JsonObject anterior = new();
        JsonObject atual = new();
        ItensDeConferenciaNoEnvelope.Escrever(anterior, lidos);
        ItensDeConferenciaNoEnvelope.Escrever(atual, atuais);
        JsonNode.DeepEquals(anterior, atual).Should().BeTrue();
    }

    private static JsonArray Itens() => new(
        new JsonObject { ["chave"] = "geral", ["texto"] = "Geral", ["condicoes"] = null },
        new JsonObject { ["chave"] = "nenhum", ["texto"] = "Nenhum", ["condicoes"] = new JsonArray() },
        new JsonObject { ["chave"] = "condicional", ["texto"] = "Condicional", ["condicoes"] = JsonNode.Parse(Condicoes) });

    private static void ComparacoesSemContexto(JsonNode condicoes)
    {
        JsonNode copia = condicoes.DeepClone();
        foreach (JsonArray alternativa in copia.AsArray().OfType<JsonArray>())
            foreach (JsonObject comparacao in alternativa.OfType<JsonObject>()) comparacao.Remove("contexto");
        JsonNode.DeepEquals(copia, JsonNode.Parse(Condicoes)).Should().BeTrue();
    }

    private static JsonObject Banca(JsonObject documento, bool etapa) => etapa
        ? documento["etapas"]![0]!["bancas"]![0]!.AsObject()
        : documento["bancasRequeridas"]![0]!.AsObject();

    private static IReadOnlyList<ItemDeConferencia> Ler(LeitorEnvelope leitor, JsonObject documento, bool etapa)
    {
        if (!etapa) return LeituraDoCronograma.LerBancasRequeridas(leitor, documento, "fase").Conferencias.Single().Itens;
        List<ConferenciaDaBancaDeclarada> conferencias = [];
        LeituraDasEtapas.LerEtapas(leitor, documento, conferencias);
        return conferencias.Single().Itens;
    }
}
