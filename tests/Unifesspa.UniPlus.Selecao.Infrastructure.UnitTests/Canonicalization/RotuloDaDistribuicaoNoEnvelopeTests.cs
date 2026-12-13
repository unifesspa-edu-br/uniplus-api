namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class RotuloDaDistribuicaoNoEnvelopeTests
{
    private const string Forma = "formaDeAtribuicaoAosAvaliadores";
    private const string Rotulo = Forma + "Rotulo";

    [Theory]
    [InlineData(FormaDeAtribuicaoAosAvaliadores.Automatica, "Automática")]
    [InlineData(FormaDeAtribuicaoAosAvaliadores.Manual, "Manual")]
    [InlineData(FormaDeAtribuicaoAosAvaliadores.EscolhaDoAvaliador, "Escolha pelo avaliador")]
    public void Escrever_FormaDeclarada_CongelaRotulo(FormaDeAtribuicaoAosAvaliadores forma, string esperado)
    {
        JsonObject banca = [];
        DistribuicaoDaBancaNoEnvelope.Escrever(banca, null, forma);
        banca["contexto"]![Rotulo]!.GetValue<string>().Should().Be(esperado);
        LeitorEnvelope leitor = new();
        leitor.ExigirChaves(banca, "banca", ChavesDaBancaNoEnvelope.ChavesDaDistribuicao);
        leitor.Falhou.Should().BeFalse();
    }

    [Fact]
    public void Escrever_FormaAusente_NaoEscreveRotulo()
    {
        JsonObject banca = [];
        DistribuicaoDaBancaNoEnvelope.Escrever(banca, null, null);
        banca["contexto"].Should().BeNull();
    }

    [Fact]
    public void Ler_RotuloNaoTextual_RecusaContexto()
    {
        JsonObject banca = [];
        DistribuicaoDaBancaNoEnvelope.Escrever(banca, null, FormaDeAtribuicaoAosAvaliadores.Manual);
        banca["contexto"]![Rotulo] = 1;
        LeitorEnvelope leitor = new();
        leitor.ExigirChaves(banca, "banca", ChavesDaBancaNoEnvelope.ChavesDaDistribuicao);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("contexto");
    }

    [Fact]
    public void Ler_RotuloSemCodigoNaVersaoAnterior_RecusaContexto()
    {
        JsonObject banca = new() { ["contexto"] = new JsonObject { [Rotulo] = "Manual" } };
        LeitorEnvelope leitor = new("0.0.59");
        leitor.ExigirChaves(banca, "banca");
        leitor.Falhou.Should().BeTrue();
    }
}
