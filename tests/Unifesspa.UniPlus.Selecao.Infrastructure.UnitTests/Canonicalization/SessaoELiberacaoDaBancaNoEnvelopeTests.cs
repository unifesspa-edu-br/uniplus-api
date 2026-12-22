namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Cenarios;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class SessaoELiberacaoDaBancaNoEnvelopeTests
{
    private static readonly DateTimeOffset Data = new(2027, 2, 1, 3, 0, 0, 123, TimeSpan.Zero);

    [Fact]
    public void BancaDaFase_PresencialComLiberacao_VoltaIgualPeloEnvelope()
    {
        JsonObject fase = Fase(SessaoDaBanca.Criar("PRESENCIAL", "Sala 3", null, "banca").Value, Data);
        JsonObject banca = fase["bancasRequeridas"]![0]!.AsObject();
        (banca["formaDaSessao"]!.GetValue<string>(), banca["localDaSessao"]!.GetValue<string>()).Should().Be(("PRESENCIAL", "Sala 3"));
        banca["enderecoInstitucionalDaSessao"].Should().BeNull();
        banca["dataDeLiberacaoDaDeclaracao"]!.GetValue<string>().Should().Be("2027-02-01T03:00:00.123000Z");
        LeitorEnvelope leitor = new();
        BancaRequerida lida = LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase").Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        (lida.Sessao?.Forma, lida.Sessao?.Local, lida.Sessao?.EnderecoInstitucional, lida.Liberacao?.Data).Should().Be(("PRESENCIAL", "Sala 3", null, Data));
    }

    [Fact]
    public void BancaDaFase_Ausente_EscreveNuloExplicitoELeAusente()
    {
        JsonObject fase = Fase(null, null);
        JsonObject banca = fase["bancasRequeridas"]![0]!.AsObject();
        SessaoELiberacaoDaBancaNoEnvelope.Chaves.Should().OnlyContain(chave => banca.ContainsKey(chave) && banca[chave] == null);
        LeitorEnvelope leitor = new();
        BancaRequerida lida = LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase").Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        (lida.Sessao?.Forma, lida.Sessao?.Local, lida.Sessao?.EnderecoInstitucional, lida.Liberacao?.Data).Should().Be((null, null, null, null));
    }

    [Fact]
    public void BancaDaEtapa_VideoconferenciaComLiberacao_VoltaIgualPeloEnvelope()
    {
        JsonObject etapas = Etapas(SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, "https://sala.exemplo.test/a", "banca").Value, Data);
        LeitorEnvelope leitor = new();
        BancaDaEtapa lida = LeituraDasEtapas.LerEtapas(leitor, etapas).Single().Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        (lida.Sessao?.Forma, lida.Sessao?.Local, lida.Sessao?.EnderecoInstitucional, lida.Liberacao?.Data).Should().Be(("VIDEOCONFERENCIA", null, "https://sala.exemplo.test/a", Data));
    }

    [Fact]
    public void BancaDaEtapa_Ausente_EscreveNuloExplicitoELeAusente()
    {
        JsonObject etapas = Etapas(null, null);
        JsonObject banca = etapas["etapas"]![0]!["bancas"]![0]!.AsObject();
        SessaoELiberacaoDaBancaNoEnvelope.Chaves.Should().OnlyContain(chave => banca.ContainsKey(chave) && banca[chave] == null);
        LeitorEnvelope leitor = new();
        BancaDaEtapa lida = LeituraDasEtapas.LerEtapas(leitor, etapas).Single().Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        (lida.Sessao?.Forma, lida.Liberacao?.Data).Should().Be((null, null));
    }

    [Theory]
    [InlineData("formaDaSessao")]
    [InlineData("localDaSessao")]
    [InlineData("enderecoInstitucionalDaSessao")]
    [InlineData("dataDeLiberacaoDaDeclaracao")]
    public void BancaDaFase_ChaveAusenteNaVersaoAtual_EhMalformada(string chave)
    {
        JsonObject fase = Fase(SessaoDaBanca.Criar("PRESENCIAL", "Sala 3", null, "banca").Value, Data);
        fase["bancasRequeridas"]![0]!.AsObject().Remove(chave);
        LeitorEnvelope leitor = new();
        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase");
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave).And.Contain("está ausente");
    }

    [Theory]
    [InlineData("formaDaSessao")]
    [InlineData("localDaSessao")]
    [InlineData("enderecoInstitucionalDaSessao")]
    [InlineData("dataDeLiberacaoDaDeclaracao")]
    public void BancaDaFase_ChaveNaVersaoAnterior_EhMalformada(string chave)
    {
        JsonObject fase = Fase(null, null);
        JsonObject banca = fase["bancasRequeridas"]![0]!.AsObject();
        foreach (string outra in ChavesDaBancaNoEnvelope.ChavesDaDistribuicao.Concat(SessaoELiberacaoDaBancaNoEnvelope.Chaves).Concat(ConferenciaDaBancaNoEnvelope.Chaves).Append(ImpedimentoDeQuemAvaliouNoEnvelope.Chave).Append(DistribuicaoDaBancaNoEnvelope.ChaveDoCriterio).Where(outra => outra != chave))
        {
            banca.Remove(outra);
        }

        LeitorEnvelope leitor = new("0.0.59");
        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase");
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave).And.Contain("não pertence a esta versão");
    }

    [Fact]
    public void BancaDaEtapa_ChaveNaVersaoAnterior_EhMalformada()
    {
        JsonObject etapas = Etapas(null, null);
        JsonObject banca = etapas["etapas"]![0]!["bancas"]![0]!.AsObject();
        ChavesDaBancaNoEnvelope.ChavesDaDistribuicao.ToList().ForEach(chave => banca.Remove(chave));
        LeitorEnvelope leitor = new("0.0.59");
        LeituraDasEtapas.LerEtapas(leitor, etapas);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("não pertence a esta versão");
    }

    [Fact]
    public void BancaDaFase_VersaoAnteriorSemAsChaves_LeComoAusente()
    {
        JsonObject fase = Fase(null, null);
        JsonObject banca = fase["bancasRequeridas"]![0]!.AsObject();
        foreach (string chave in ChavesDaBancaNoEnvelope.ChavesDaDistribuicao.Concat(SessaoELiberacaoDaBancaNoEnvelope.Chaves).Concat(ConferenciaDaBancaNoEnvelope.Chaves).Append(ImpedimentoDeQuemAvaliouNoEnvelope.Chave).Append(DistribuicaoDaBancaNoEnvelope.ChaveDoCriterio))
        {
            banca.Remove(chave);
        }

        LeitorEnvelope leitor = new("0.0.59");
        BancaRequerida lida = LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase").Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        (lida.Sessao?.Forma, lida.Liberacao?.Data).Should().Be((null, null));
    }

    [Theory]
    [InlineData("PRESENCIAL", null, null)]
    [InlineData("PRESENCIAL", "Sala 3", "https://sala.exemplo.test")]
    [InlineData(null, "Sala 3", null)]
    [InlineData("OUTRA", null, null)]
    [InlineData("VIDEOCONFERENCIA", null, "http://sala.exemplo.test")]
    public void BancaDaFase_SessaoIncoerenteNoEnvelope_EhMalformada(string? forma, string? local, string? endereco)
    {
        JsonObject fase = Fase(null, null);
        JsonObject banca = fase["bancasRequeridas"]![0]!.AsObject();
        (banca["formaDaSessao"], banca["localDaSessao"], banca["enderecoInstitucionalDaSessao"]) = (forma, local, endereco);
        LeitorEnvelope leitor = new();
        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase");
        leitor.Falhou.Should().BeTrue();
    }

    [Theory]
    [InlineData("2027-02-01T00:00:00-03:00")]
    [InlineData("amanhã")]
    public void BancaDaFase_LiberacaoForaDoInstanteOficial_EhMalformada(string data)
    {
        JsonObject fase = Fase(null, Data);
        fase["bancasRequeridas"]![0]!["dataDeLiberacaoDaDeclaracao"] = data;
        LeitorEnvelope leitor = new();
        LeituraDoCronograma.LerBancasRequeridas(leitor, fase, "fase");
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("dataDeLiberacaoDaDeclaracao");
    }

    [Fact]
    public void Declaracao_Diferente_MudaOResumoDoEnvelope()
    {
        JsonObject fase = Fase(SessaoDaBanca.Criar("PRESENCIAL", "Sala 3", null, "banca").Value, Data);
        JsonObject outra = fase.DeepClone().AsObject();
        outra["bancasRequeridas"]![0]!["localDaSessao"] = "Sala 4";
        PerfilCanonicoV1 perfil = PerfilCanonicoV1.Instancia;
        perfil.HashHex(perfil.Serializar(outra)).Should().NotBe(perfil.HashHex(perfil.Serializar(fase)));
    }

    [Theory]
    [InlineData("PRESENCIAL", "Presencial")]
    [InlineData("VIDEOCONFERENCIA", "Videoconferência")]
    public void Escrever_FormaDeclarada_CongelaORotuloNoContexto(string forma, string rotulo)
    {
        JsonObject banca = [];
        SessaoELiberacaoDaBancaNoEnvelope.Escrever(banca, forma, null, null, null);
        banca["contexto"]!["formaDaSessaoRotulo"]!.GetValue<string>().Should().Be(rotulo);
        LeitorEnvelope leitor = new();
        leitor.ExigirChaves(banca, "banca", SessaoELiberacaoDaBancaNoEnvelope.Chaves);
        leitor.Falhou.Should().BeFalse();
    }

    [Fact]
    public void Escrever_SemForma_NaoEscreveRotulo()
    {
        JsonObject banca = [];
        SessaoELiberacaoDaBancaNoEnvelope.Escrever(banca, null, null, null, null);
        banca["contexto"].Should().BeNull();
    }

    private static JsonObject Fase(SessaoDaBanca? sessao, DateTimeOffset? liberacao)
    {
        BancaRequerida banca = BancaRequerida.Criar(Chave(), Tipo(), []);
        banca.DeclararSessaoELiberacao(sessao, liberacao is { } data ? LiberacaoDaDeclaracaoDeParticipacao.Criar(data, "banca").Value : null);
        OrigemDoTipoDeFase origem = OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "SELECAO", OrigemDataFase.NoEdital, false, false, false, false);
        FaseCronograma fase = FaseCronograma.Reidratar(ChaveLocal.Criar("fase").Value, Guid.NewGuid(), origem,
            new DecisoesDeCronogramaDaFase(1, null, null, null), new PublicacoesDaFase([], null), [banca]);
        return JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(ApoioDasIdentidadesDasBancasNoEnvelope.SerializarFase(fase)))!.AsObject();
    }

    private static JsonObject Etapas(SessaoDaBanca? sessao, DateTimeOffset? liberacao)
    {
        ProcessoSeletivo processo = ProcessoComEtapaBuilder.Criar();
        BancaDaEtapa banca = BancaDaEtapa.Criar(Chave(), Tipo());
        banca.DeclararSessaoELiberacao(sessao, liberacao is { } data ? LiberacaoDaDeclaracaoDeParticipacao.Criar(data, "banca").Value : null);
        processo.Etapas.Single().DefinirBancas([banca]);
        JsonObject documento = new() { ["etapas"] = ApoioDasIdentidadesDasBancasNoEnvelope.SerializarEtapas(processo) };
        return JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(documento))!.AsObject();
    }

    private static ChaveLocal Chave() => ChaveLocal.Criar("banca").Value;

    private static TipoDeBancaCopiado Tipo() => new(Guid.NewGuid(), TipoDeBanca.AnaliseDocumental, "Banca", PapelDaBanca.AvaliaOMerito, false, false, []);
}
