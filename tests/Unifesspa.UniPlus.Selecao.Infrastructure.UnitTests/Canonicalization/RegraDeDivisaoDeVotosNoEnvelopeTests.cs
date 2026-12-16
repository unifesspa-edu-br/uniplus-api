namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Cenarios;

public sealed class RegraDeDivisaoDeVotosNoEnvelopeTests
{
    private const string Chave = RegraDeDivisaoDeVotosNoEnvelope.Chave;
    private const string Codigo = "RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA";

    [Fact]
    public void Etapa_ComRegra_EscreveCodigoERotuloEVoltaIgual()
    {
        JsonObject etapas = Etapas(RegraDeDivisaoDeVotos.ResultadoFavoravelAPessoaCandidata);
        JsonObject etapa = etapas["etapas"]![0]!.AsObject();
        etapa[Chave]!.GetValue<string>().Should().Be(Codigo);
        etapa["contexto"]![$"{Chave}Rotulo"]!.GetValue<string>().Should().Be("Resultado favorável à pessoa candidata");
        LeitorEnvelope leitor = new();
        EtapaProcesso lida = LeituraDasEtapas.LerEtapas(leitor, etapas).Single();
        leitor.Falhou.Should().BeFalse();
        lida.RegraDeDivisaoDeVotos.Should().Be(RegraDeDivisaoDeVotos.ResultadoFavoravelAPessoaCandidata);
    }

    [Fact]
    public void Etapa_SemRegra_EscreveNuloExplicitoSemRotuloELeAusente()
    {
        JsonObject etapas = Etapas(null);
        JsonObject etapa = etapas["etapas"]![0]!.AsObject();
        etapa.ContainsKey(Chave).Should().BeTrue();
        etapa[Chave].Should().BeNull();
        etapa["contexto"]!.AsObject().ContainsKey($"{Chave}Rotulo").Should().BeFalse();
        LeitorEnvelope leitor = new();
        EtapaProcesso lida = LeituraDasEtapas.LerEtapas(leitor, etapas).Single();
        leitor.Falhou.Should().BeFalse();
        lida.RegraDeDivisaoDeVotos.Should().BeNull();
    }

    [Fact]
    public void Etapa_ChaveAusenteNaVersaoAtual_EhMalformada()
    {
        JsonObject etapas = Etapas(RegraDeDivisaoDeVotos.ResultadoFavoravelAPessoaCandidata);
        etapas["etapas"]![0]!.AsObject().Remove(Chave);
        LeitorEnvelope leitor = new();
        LeituraDasEtapas.LerEtapas(leitor, etapas);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(Chave).And.Contain("está ausente");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Codigo)]
    public void Etapa_ChaveNaVersaoAnterior_EhMalformada(string? valor)
    {
        JsonObject etapas = Etapas(null);
        JsonObject etapa = etapas["etapas"]![0]!.AsObject();
        EnvelopeDaVersao0060ComDeclaracoesNulas.RetirarAsChavesNovasDaEtapa(etapa);
        etapa[Chave] = valor;
        LeitorEnvelope leitor = new("0.0.59");
        LeituraDasEtapas.LerEtapas(leitor, etapas);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(Chave).And.Contain("não pertence a esta versão");
    }

    [Fact]
    public void Etapa_VersaoAnteriorSemAChave_LeComoAusente()
    {
        JsonObject etapas = Etapas(null);
        JsonObject etapa = etapas["etapas"]![0]!.AsObject();
        EnvelopeDaVersao0060ComDeclaracoesNulas.RetirarAsChavesNovasDaEtapa(etapa);
        LeitorEnvelope leitor = new("0.0.59");
        EtapaProcesso lida = LeituraDasEtapas.LerEtapas(leitor, etapas).Single();
        leitor.Falhou.Should().BeFalse();
        lida.RegraDeDivisaoDeVotos.Should().BeNull();
    }

    [Theory]
    [InlineData("OUTRA_REGRA")]
    [InlineData("resultado_favoravel_a_pessoa_candidata")]
    [InlineData("")]
    public void Etapa_CodigoDesconhecidoNoEnvelope_EhMalformada(string codigo)
    {
        JsonObject etapas = Etapas(null);
        etapas["etapas"]![0]![Chave] = codigo;
        LeitorEnvelope leitor = new();
        LeituraDasEtapas.LerEtapas(leitor, etapas);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(Chave);
    }

    [Fact]
    public void Etapa_RegraDiferente_MudaOResumoDoEnvelope()
    {
        JsonObject com = Etapas(RegraDeDivisaoDeVotos.ResultadoFavoravelAPessoaCandidata);
        JsonObject sem = com.DeepClone().AsObject();
        sem["etapas"]![0]![Chave] = null;
        PerfilCanonicoV1 perfil = PerfilCanonicoV1.Instancia;
        perfil.HashHex(perfil.Serializar(sem)).Should().NotBe(perfil.HashHex(perfil.Serializar(com)));
    }

    [Fact]
    public void Chaves_PorVersao_SoAAtualAGuarda()
    {
        RegraDeDivisaoDeVotosNoEnvelope.ChavesDaVersao("0.0.59").Should().BeEmpty();
        RegraDeDivisaoDeVotosNoEnvelope.ChavesDaVersao("0.0.60").Should().Equal(Chave);
        RegraDeDivisaoDeVotosNoEnvelope.ChavesDaVersao("0.0.61").Should().Equal(Chave);
    }

    private static JsonObject Etapas(RegraDeDivisaoDeVotos? regra)
    {
        ProcessoSeletivo processo = ProcessoComEtapaBuilder.Criar();
        processo.Etapas.Single().AdotarRegraDeDivisaoDeVotos(regra);
        JsonObject documento = new() { ["etapas"] = ApoioDasIdentidadesDasBancasNoEnvelope.SerializarEtapas(processo) };
        return JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(documento))!.AsObject();
    }
}
