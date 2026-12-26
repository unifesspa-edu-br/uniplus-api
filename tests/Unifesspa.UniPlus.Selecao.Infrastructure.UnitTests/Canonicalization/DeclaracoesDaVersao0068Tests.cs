namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using static Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization.ApoioDasBancasCitadasNoEnvelope;

public sealed class DeclaracoesDaVersao0068Tests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LerBanca_ComDeclaracoes_RestauraValores(bool declarada)
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(Chave(), Tipo());
        if (declarada)
        {
            banca.DeclararDistribuicaoDosCadastros(null, null, "banca", "QUEM_AVALIOU");
            banca.DeclararRedesignacao(false, true);
            banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.OutraBancaDaAnalise);
        }
        JsonObject documento = Etapas([], banca);
        ConferirChaves(documento);
        LeitorEnvelope leitor = new("0.0.68");
        BancaDaEtapa lida = LeituraDasEtapas.LerEtapas(leitor, documento).Single().Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        ConferirValores(lida, declarada);
    }

    private static void ConferirChaves(JsonObject documento)
    {
        JsonObject escrita = documento["etapas"]![0]!["bancas"]![0]!.AsObject();
        escrita.ContainsKey("criterioDeAtribuicaoDoRecurso").Should().BeTrue();
        escrita.ContainsKey("presidenciaPodeRedesignarAnalise").Should().BeTrue();
        escrita.ContainsKey("presidenciaPodeRedesignarRecurso").Should().BeTrue();
        escrita.ContainsKey("bancaQueJulgaORecurso").Should().BeTrue();
    }

    private static void ConferirValores(BancaDaEtapa lida, bool declarada)
    {
        lida.Distribuicao.CriterioDeAtribuicaoDoRecurso.Should().Be(declarada ? CriterioDeAtribuicaoDoRecurso.QuemAvaliou : null);
        lida.PresidenciaPodeRedesignarAnalise.Should().Be(declarada ? false : null);
        lida.PresidenciaPodeRedesignarRecurso.Should().Be(declarada ? true : null);
        lida.BancaQueJulgaORecurso.Should().Be(declarada ? BancaQueJulgaORecurso.OutraBancaDaAnalise : null);
    }

    [Fact]
    public void LerBanca_Versao0067_ConservaAusenciaDasDeclaracoes()
    {
        JsonObject documento = Etapas([], BancaDaEtapa.Criar(Chave(), Tipo()));
        JsonObject banca = documento["etapas"]![0]!["bancas"]![0]!.AsObject();
        foreach (string chave in ChavesDaBancaNoEnvelope.DaEtapa("0.0.68").Except(ChavesDaBancaNoEnvelope.DaEtapa("0.0.67"))) banca.Remove(chave);
        LeitorEnvelope leitor = new("0.0.67");
        BancaDaEtapa lida = LeituraDasEtapas.LerEtapas(leitor, documento).Single().Bancas.Single();
        leitor.Falhou.Should().BeFalse();
        lida.PresidenciaPodeRedesignarAnalise.Should().BeNull();
        lida.Distribuicao.CriterioDeAtribuicaoDoRecurso.Should().BeNull();
    }
}
