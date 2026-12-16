namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Cenarios;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ComposicaoDaRegraNoEnvelopeTests
{
    private const string Faixa = "faixaDeIntegrantes";
    private const string Vice = "temVicePresidente";

    [Fact]
    public void Regra_ComFaixaEVice_VoltaIgualPeloEnvelope()
    {
        RegraDeDeliberacao original = Regra(new FaixaDeIntegrantes(2, 5), true);
        JsonObject banca = Banca(original);
        JsonObject bloco = banca["regraDeDeliberacao"]!.AsObject();
        bloco[Faixa]!["minimo"]!.GetValue<int>().Should().Be(2);
        bloco[Faixa]!["maximo"]!.GetValue<int>().Should().Be(5);
        bloco[Vice]!.GetValue<bool>().Should().BeTrue();
        bloco["integrantes"].Should().BeNull();
        LeitorEnvelope leitor = new();
        RegraDeDeliberacao? lida = RegraDeDeliberacaoNoEnvelope.Ler(leitor, banca, "banca");
        leitor.Falhou.Should().BeFalse();
        lida.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void Regra_SemFaixaESemVice_EscreveNuloExplicitoELeAusente()
    {
        RegraDeDeliberacao original = Regra(null, null);
        JsonObject bloco = Banca(original)["regraDeDeliberacao"]!.AsObject();
        bloco.ContainsKey(Faixa).Should().BeTrue();
        bloco.ContainsKey(Vice).Should().BeTrue();
        bloco[Faixa].Should().BeNull();
        bloco[Vice].Should().BeNull();
        LeitorEnvelope leitor = new();
        RegraDeDeliberacao? lida = RegraDeDeliberacaoNoEnvelope.Ler(leitor, Banca(original), "banca");
        leitor.Falhou.Should().BeFalse();
        (lida!.FaixaDeIntegrantes, lida.TemVicePresidente).Should().Be((null, null));
    }

    [Fact]
    public void Regra_ComViceFalso_PreservaOFalso()
    {
        LeitorEnvelope leitor = new();
        RegraDeDeliberacao? lida = RegraDeDeliberacaoNoEnvelope.Ler(leitor, Banca(Regra(null, false)), "banca");
        leitor.Falhou.Should().BeFalse();
        lida!.TemVicePresidente.Should().BeFalse();
    }

    [Theory]
    [InlineData(Faixa)]
    [InlineData(Vice)]
    public void Regra_ChaveAusenteNaVersaoAtual_EhMalformada(string chave)
    {
        JsonObject banca = Banca(Regra(new FaixaDeIntegrantes(2, 5), true));
        banca["regraDeDeliberacao"]!.AsObject().Remove(chave);
        LeitorEnvelope leitor = new();
        RegraDeDeliberacaoNoEnvelope.Ler(leitor, banca, "banca");
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave);
    }

    [Theory]
    [InlineData(Faixa)]
    [InlineData(Vice)]
    public void Regra_ChaveNovaNaVersaoAnterior_EhMalformada(string chave)
    {
        JsonObject banca = Banca(Regra(null, null));
        banca["regraDeDeliberacao"]!.AsObject().Remove(chave == Faixa ? Vice : Faixa);
        LeitorEnvelope leitor = new("0.0.59");
        RegraDeDeliberacaoNoEnvelope.Ler(leitor, banca, "banca");
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave).And.Contain("não pertence a esta versão");
    }

    [Fact]
    public void Regra_VersaoAnteriorSemAsChaves_LeSemFaixaESemVice()
    {
        JsonObject banca = Banca(Regra(null, null));
        JsonObject bloco = banca["regraDeDeliberacao"]!.AsObject();
        bloco.Remove(Faixa);
        bloco.Remove(Vice);
        LeitorEnvelope leitor = new("0.0.59");
        RegraDeDeliberacao? lida = RegraDeDeliberacaoNoEnvelope.Ler(leitor, banca, "banca");
        leitor.Falhou.Should().BeFalse();
        (lida!.Integrantes, lida.FaixaDeIntegrantes, lida.TemVicePresidente).Should().Be((3, null, null));
    }

    [Fact]
    public void Regra_VersaoAnteriorSemIntegrantes_EhMalformada()
    {
        JsonObject banca = Banca(Regra(null, null));
        JsonObject bloco = banca["regraDeDeliberacao"]!.AsObject();
        bloco.Remove(Faixa);
        bloco.Remove(Vice);
        bloco["integrantes"] = null;
        LeitorEnvelope leitor = new("0.0.59");
        RegraDeDeliberacaoNoEnvelope.Ler(leitor, banca, "banca");
        leitor.Falhou.Should().BeTrue();
    }

    [Fact]
    public void Regra_ViceForaDoTipoBooleano_EhMalformada()
    {
        JsonObject banca = Banca(Regra(null, true));
        banca["regraDeDeliberacao"]![Vice] = "sim";
        LeitorEnvelope leitor = new();
        RegraDeDeliberacaoNoEnvelope.Ler(leitor, banca, "banca");
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(Vice);
    }

    [Fact]
    public void Regra_FaixaSemMaximo_EhMalformada()
    {
        JsonObject banca = Banca(Regra(new FaixaDeIntegrantes(2, 5), null));
        banca["regraDeDeliberacao"]![Faixa]!.AsObject().Remove("maximo");
        LeitorEnvelope leitor = new();
        RegraDeDeliberacaoNoEnvelope.Ler(leitor, banca, "banca");
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("maximo");
    }

    [Fact]
    public void Regra_FaixaInvertidaNoEnvelope_EhRecusadaPeloDominio()
    {
        JsonObject banca = Banca(Regra(new FaixaDeIntegrantes(2, 5), null));
        banca["regraDeDeliberacao"]![Faixa]!["maximo"] = 1;
        LeitorEnvelope leitor = new();
        RegraDeDeliberacaoNoEnvelope.Ler(leitor, banca, "banca");
        leitor.Falhou.Should().BeTrue();
    }

    [Fact]
    public void BancaDaFase_ComFaixaEVice_VoltaIgualPeloEnvelope()
    {
        RegraDeDeliberacao regra = Regra(new FaixaDeIntegrantes(2, 5), true);
        BancaRequerida banca = BancaRequerida.Criar(Chave(), Tipo(), [], regra);
        OrigemDoTipoDeFase origem = OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "SELECAO", OrigemDataFase.NoEdital, false, false, false, false);
        FaseCronograma fase = FaseCronograma.Reidratar(ChaveLocal.Criar("fase").Value, Guid.NewGuid(), origem,
            new DecisoesDeCronogramaDaFase(1, null, null, null), new PublicacoesDaFase([], null), [banca]);
        JsonObject envelope = JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(ApoioDasIdentidadesDasBancasNoEnvelope.SerializarFase(fase)))!.AsObject();
        LeitorEnvelope leitor = new();
        BancaRequerida lida = LeituraDoCronograma.LerBancasRequeridas(leitor, envelope, "fase").Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        lida.RegraDeDeliberacao.Should().BeEquivalentTo(regra);
    }

    [Fact]
    public void BancaDaEtapa_ComFaixaEVice_VoltaIgualPeloEnvelope()
    {
        RegraDeDeliberacao regra = Regra(new FaixaDeIntegrantes(2, 5), true);
        ProcessoSeletivo processo = ProcessoComEtapaBuilder.Criar();
        processo.Etapas.Single().DefinirBancas([BancaDaEtapa.Criar(Chave(), Tipo(), regra)]);
        JsonObject documento = new() { ["etapas"] = ApoioDasIdentidadesDasBancasNoEnvelope.SerializarEtapas(processo) };
        JsonObject envelope = JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(documento))!.AsObject();
        LeitorEnvelope leitor = new();
        BancaDaEtapa lida = LeituraDasEtapas.LerEtapas(leitor, envelope).Single().Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        lida.RegraDeDeliberacao.Should().BeEquivalentTo(regra);
    }

    [Fact]
    public void Regra_ComFaixaEVice_Versoes0060E0061LeemOsMesmosValores()
    {
        JsonObject banca = Banca(Regra(new FaixaDeIntegrantes(2, 5), true));
        LeitorEnvelope sessenta = new("0.0.60");
        LeitorEnvelope sessentaEUm = new("0.0.61");
        RegraDeDeliberacao? lida = RegraDeDeliberacaoNoEnvelope.Ler(sessenta, banca, "banca");
        RegraDeDeliberacao? atual = RegraDeDeliberacaoNoEnvelope.Ler(sessentaEUm, banca, "banca");
        sessenta.Falhou.Should().BeFalse();
        sessentaEUm.Falhou.Should().BeFalse();
        (lida!.FaixaDeIntegrantes!.Minimo, lida.FaixaDeIntegrantes.Maximo, lida.TemVicePresidente).Should().Be((2, 5, true));
        (atual!.FaixaDeIntegrantes!.Minimo, atual.FaixaDeIntegrantes.Maximo, atual.TemVicePresidente).Should().Be((2, 5, true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Regra_VersoesDoEnvelope_RespeitamCamposDeComposicao(bool comCampos)
    {
        JsonObject banca = Banca(Regra(null, true));
        if (!comCampos) RetirarCamposDeComposicao(banca);

        LeitorEnvelope anterior = new("0.0.59");
        LeitorEnvelope sessenta = new("0.0.60");
        LeitorEnvelope sessentaEUm = new("0.0.61");
        RegraDeDeliberacao? antiga = RegraDeDeliberacaoNoEnvelope.Ler(anterior, banca, "banca");
        RegraDeDeliberacao? lida = RegraDeDeliberacaoNoEnvelope.Ler(sessenta, banca, "banca");
        RegraDeDeliberacao? lidaAtual = RegraDeDeliberacaoNoEnvelope.Ler(sessentaEUm, banca, "banca");

        ConferirComposicao(comCampos, anterior, sessenta, sessentaEUm, antiga, lida, lidaAtual);
    }

    private static void ConferirComposicao(bool comCampos, LeitorEnvelope anterior, LeitorEnvelope sessenta, LeitorEnvelope sessentaEUm,
        RegraDeDeliberacao? antiga, RegraDeDeliberacao? lida, RegraDeDeliberacao? lidaAtual)
    {
        anterior.Falhou.Should().Be(comCampos);
        sessenta.Falhou.Should().Be(!comCampos);
        sessentaEUm.Falhou.Should().Be(sessenta.Falhou);
        if (comCampos)
        {
            lida!.TemVicePresidente.Should().BeTrue();
            lidaAtual!.TemVicePresidente.Should().Be(lida.TemVicePresidente);
            anterior.Erro.Message.Should().Contain("não pertence");
            return;
        }

        (antiga!.FaixaDeIntegrantes, antiga.TemVicePresidente).Should().Be((null, null));
        sessenta.Erro.Message.Should().Contain(Faixa);
        sessentaEUm.Erro.Message.Should().Be(sessenta.Erro.Message);
    }

    private static void RetirarCamposDeComposicao(JsonObject banca)
    {
        banca["regraDeDeliberacao"]!.AsObject().Remove(Faixa);
        banca["regraDeDeliberacao"]!.AsObject().Remove(Vice);
    }

    private static JsonObject Banca(RegraDeDeliberacao regra) =>
        JsonNode.Parse(new JsonObject { ["regraDeDeliberacao"] = RegraDeDeliberacaoNoEnvelope.Serializar(regra) }.ToJsonString())!.AsObject();

    private static RegraDeDeliberacao Regra(FaixaDeIntegrantes? faixa, bool? vice) =>
        RegraDeDeliberacao.Criar(new("ATO_INDIVIDUAL", faixa is null ? 3 : null, 1, new(null, null, null, null, null), faixa, vice)).Value!;

    private static ChaveLocal Chave() => ChaveLocal.Criar("banca").Value;

    private static TipoDeBancaCopiado Tipo() => new(Guid.NewGuid(), TipoDeBanca.AnaliseDocumental, "Banca", PapelDaBanca.AvaliaOMerito, false, false, []);
}
