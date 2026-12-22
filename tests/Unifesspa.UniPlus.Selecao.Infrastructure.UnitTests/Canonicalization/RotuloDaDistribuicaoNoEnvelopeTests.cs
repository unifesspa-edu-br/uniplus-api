namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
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
        DistribuicaoDaBancaNoEnvelope.Escrever(banca, Distribuicao(forma.Codigo(), null));
        banca["contexto"]![Rotulo]!.GetValue<string>().Should().Be(esperado);
        LeitorEnvelope leitor = new();
        leitor.ExigirChaves(banca, "banca", [.. ChavesDaBancaNoEnvelope.ChavesDaDistribuicao, DistribuicaoDaBancaNoEnvelope.ChaveDoCriterio]);
        leitor.Falhou.Should().BeFalse();
    }

    [Fact]
    public void Escrever_FormaAusente_NaoEscreveRotulo()
    {
        JsonObject banca = [];
        DistribuicaoDaBancaNoEnvelope.Escrever(banca, DistribuicaoDosCadastrosDaBanca.NaoDeclarada);
        banca["contexto"].Should().BeNull();
    }

    [Fact]
    public void Ler_RotuloNaoTextual_RecusaContexto()
    {
        JsonObject banca = [];
        DistribuicaoDaBancaNoEnvelope.Escrever(banca, Distribuicao("MANUAL", null));
        banca["contexto"]![Rotulo] = 1;
        LeitorEnvelope leitor = new();
        leitor.ExigirChaves(banca, "banca", [.. ChavesDaBancaNoEnvelope.ChavesDaDistribuicao, DistribuicaoDaBancaNoEnvelope.ChaveDoCriterio]);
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

    [Theory]
    [InlineData(CriterioDeAtribuicaoDoRecurso.PreferirQuemAvaliou, "Preferir quem avaliou")]
    [InlineData(CriterioDeAtribuicaoDoRecurso.SomenteOutroAvaliador, "Somente outro avaliador")]
    [InlineData(CriterioDeAtribuicaoDoRecurso.SemPreferencia, "Sem preferência")]
    public void Escrever_CriterioDeclarado_CongelaCodigoERotulo(CriterioDeAtribuicaoDoRecurso criterio, string esperado)
    {
        JsonObject banca = [];
        DistribuicaoDaBancaNoEnvelope.Escrever(banca, Distribuicao(null, criterio.Codigo()));
        banca["criterioDeAtribuicaoDoRecurso"]!.GetValue<string>().Should().Be(criterio.Codigo());
        banca["contexto"]!["criterioDeAtribuicaoDoRecursoRotulo"]!.GetValue<string>().Should().Be(esperado);
    }

    private static DistribuicaoDosCadastrosDaBanca Distribuicao(string? forma, string? criterio) =>
        DistribuicaoDosCadastrosDaBanca.Criar(null, forma, criterio, "banca").Value!;
}
