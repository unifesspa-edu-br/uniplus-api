namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

public sealed class SessaoELiberacaoDasBancasDoDocumentoLidaTests
{
    private static BancaNoDocumento DaFase(string banca) => DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(
        $$$"""{"cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"FASE","bancasRequeridas":[{{{banca}}}]}]}}""")!.AsObject()).Fases.Single().Bancas.Single();

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void De_ImpedimentoNaBancaDaFase_CopiaOValor(string valor, bool esperado)
    {
        BancaNoDocumento banca = DaFase($$$"""{"chave":"b","tipoBancaCodigo":"BANCA","impedeQuemAvaliouDeJulgarORecurso":{{{valor}}}}""");

        banca.ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(esperado);
    }

    [Fact]
    public void De_ImpedimentoAusenteNaBancaDaFase_LeFalso()
    {
        DaFase("""{"chave":"b","tipoBancaCodigo":"BANCA"}""").ImpedeQuemAvaliouDeJulgarORecurso.Should().BeFalse();
    }

    [Fact]
    public void De_SessaoPresencialELiberacaoUtc_CopiaOsValores()
    {
        BancaNoDocumento banca = DaFase("""{"chave":"b","tipoBancaCodigo":"BANCA","formaDaSessao":{"forma":"PRESENCIAL","local":"Sala 3"},"declaracaoDeParticipacao":{"liberacao":{"data":"2027-02-01T03:00:00Z"}}}""");

        (banca.FormaDaSessao, banca.LiberacaoDaDeclaracao).Should().Be((
            new SessaoDeclarada("PRESENCIAL", "Sala 3"),
            new LiberacaoDeclarada(new DateTimeOffset(2027, 2, 1, 3, 0, 0, TimeSpan.Zero))));
    }

    [Fact]
    public void De_Videoconferencia_CopiaOEndereco()
    {
        BancaNoDocumento banca = DaFase("""{"chave":"b","tipoBancaCodigo":"BANCA","formaDaSessao":{"forma":"VIDEOCONFERENCIA","enderecoInstitucional":"https://sala.exemplo.test"}}""");

        banca.FormaDaSessao!.EnderecoInstitucional.Should().Be("https://sala.exemplo.test");
        banca.LiberacaoDaDeclaracao.Should().BeNull();
    }

    [Fact]
    public void De_BancaSemOsBlocos_LeAusente()
    {
        BancaNoDocumento banca = DaFase("""{"chave":"b","tipoBancaCodigo":"BANCA"}""");

        (banca.FormaDaSessao, banca.LiberacaoDaDeclaracao).Should().Be((null, null));
    }

    [Fact]
    public void De_DeclaracaoDeParticipacaoSemLiberacao_LeAusente()
    {
        BancaNoDocumento banca = DaFase("""{"chave":"b","tipoBancaCodigo":"BANCA","declaracaoDeParticipacao":{}}""");

        banca.LiberacaoDaDeclaracao.Should().BeNull();
    }

    [Fact]
    public void De_LiberacaoComMarco_SegueComOMarcoParaODominioRecusar()
    {
        BancaNoDocumento banca = DaFase("""{"chave":"b","tipoBancaCodigo":"BANCA","declaracaoDeParticipacao":{"liberacao":{"marco":"RESULTADO_DEFINITIVO_PUBLICADO"}}}""");

        banca.LiberacaoDaDeclaracao.Should().Be(new LiberacaoDeclarada(null, "RESULTADO_DEFINITIVO_PUBLICADO"));
    }

    [Fact]
    public void De_DataComDeslocamentoDiferenteDeUtc_PreservaODeslocamentoParaODominioRecusar()
    {
        BancaNoDocumento banca = DaFase("""{"chave":"b","tipoBancaCodigo":"BANCA","declaracaoDeParticipacao":{"liberacao":{"data":"2027-02-01T00:00:00-03:00"}}}""");

        banca.LiberacaoDaDeclaracao!.Data.Should().Be(new DateTimeOffset(2027, 2, 1, 0, 0, 0, TimeSpan.FromHours(-3)));
        banca.LiberacaoDaDeclaracao.Data!.Value.Offset.Should().Be(TimeSpan.FromHours(-3));
    }

    [Theory]
    [InlineData("2027-02-01T00:00:00")]
    [InlineData("amanhã")]
    public void De_DataSemDeslocamentoOuMalEscrita_LeSemData(string data)
    {
        BancaNoDocumento banca = DaFase($$$$"""{"chave":"b","tipoBancaCodigo":"BANCA","declaracaoDeParticipacao":{"liberacao":{"data":"{{{{data}}}}"}}}""");

        banca.LiberacaoDaDeclaracao!.Data.Should().BeNull();
    }
}
