namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using static Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization.ApoioDasBancasCitadasNoEnvelope;

public sealed class ImpedimentoDeQuemAvaliouNoEnvelopeTests
{
    private const string ChaveDoImpedimento = ImpedimentoDeQuemAvaliouNoEnvelope.Chave;

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, null)]
    [InlineData(false, null)]
    public void Banca_Declaracao_VoltaPeloEnvelope(bool fase, bool? impede)
    {
        JsonObject documento = CriarDocumento(fase, impede);
        JsonObject banca = ObterBanca(documento, fase);
        banca.ContainsKey(ChaveDoImpedimento).Should().BeTrue();
        if (impede.HasValue) banca[ChaveDoImpedimento]!.GetValue<bool>().Should().Be(impede.Value);
        else banca[ChaveDoImpedimento].Should().BeNull();
        LeitorEnvelope leitor = new();
        Ler(documento, fase, leitor).Should().Be(impede);
        leitor.Falhou.Should().BeFalse();
    }

    [Theory]
    [InlineData(true, "\"texto\"")]
    [InlineData(false, "\"texto\"")]
    [InlineData(true, "1")]
    [InlineData(false, "1")]
    public void Banca_ValorInvalido_EhMalformada(bool fase, string valor)
    {
        JsonObject documento = CriarDocumento(fase, false);
        ObterBanca(documento, fase)[ChaveDoImpedimento] = JsonNode.Parse(valor);
        LeitorEnvelope leitor = new();
        Ler(documento, fase, leitor);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(ChaveDoImpedimento);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Banca_ChaveAusenteNaVersaoAtual_EhMalformada(bool fase)
    {
        JsonObject documento = CriarDocumento(fase, false);
        ObterBanca(documento, fase).Remove(ChaveDoImpedimento);
        LeitorEnvelope leitor = new();
        Ler(documento, fase, leitor);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(ChaveDoImpedimento).And.Contain("está ausente");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Banca_ChaveNaVersaoAnterior_EhRecusada(bool fase)
    {
        JsonObject documento = CriarDocumento(fase, false);
        if (!fase) EnvelopeDaVersao0060ComDeclaracoesNulas.RetirarAsChavesNovasDaEtapa(documento["etapas"]![0]!.AsObject());
        JsonObject banca = ObterBanca(documento, fase);
        foreach (string chave in ChavesDaBancaNoEnvelope.DaEtapa("0.0.60").Except(ChavesDaBancaNoEnvelope.DaEtapa("0.0.59"))) banca.Remove(chave);
        CriterioDoRecursoNasBancasDoEnvelope.Retirar(banca);
        banca[ChaveDoImpedimento] = null;
        LeitorEnvelope leitor = new("0.0.59");
        Ler(documento, fase, leitor);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(ChaveDoImpedimento).And.Contain("não pertence a esta versão");
    }

    private static JsonObject CriarDocumento(bool fase, bool? impede)
    {
        if (!fase)
        {
            BancaDaEtapa bancaDaEtapa = BancaDaEtapa.Criar(Chave(), Tipo());
            bancaDaEtapa.DeclararImpedimentoDeQuemAvaliou(impede);
            return Etapas([], bancaDaEtapa);
        }
        BancaRequerida bancaDaFase = BancaRequerida.Criar(Chave(), Tipo(), []);
        bancaDaFase.DeclararImpedimentoDeQuemAvaliou(impede);
        return Fase([], bancaDaFase);
    }

    private static JsonObject ObterBanca(JsonObject documento, bool fase) => fase
        ? documento["bancasRequeridas"]![0]!.AsObject()
        : documento["etapas"]![0]!["bancas"]![0]!.AsObject();

    private static bool? Ler(JsonObject documento, bool fase, LeitorEnvelope leitor)
    {
        if (fase) return LeituraDoCronograma.LerBancasRequeridas(leitor, documento, "fase").Bancas.SingleOrDefault()?.ImpedeQuemAvaliouDeJulgarORecurso;
        return LeituraDasEtapas.LerEtapas(leitor, documento).SingleOrDefault()?.Bancas.SingleOrDefault()?.ImpedeQuemAvaliouDeJulgarORecurso;
    }
}
