namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

public sealed class RegraDeDivisaoDeVotosNaExportacaoTests
{
    [Fact]
    public void Projetar_EtapaPublicadaComARegra_ExportaCodigoERotuloCongelado()
    {
        JsonObject etapa = Projetada("""{"chave":"etapa","regraDeDivisaoDeVotos":"RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA","contexto":{"regraDeDivisaoDeVotosRotulo":"Texto histórico"}}""");

        etapa["regraDeDivisaoDeVotos"]!.GetValue<string>().Should().Be("RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA");
        etapa["regraDeDivisaoDeVotosRotulo"]!.GetValue<string>().Should().Be("Texto histórico");
    }

    [Theory]
    [InlineData("""{"chave":"etapa"}""")]
    [InlineData("""{"chave":"etapa","regraDeDivisaoDeVotos":null}""")]
    public void Projetar_EtapaPublicadaSemARegra_NaoMostraOsCampos(string etapa)
    {
        JsonObject projetada = Projetada(etapa);

        projetada.ContainsKey("regraDeDivisaoDeVotos").Should().BeFalse();
        projetada.ContainsKey("regraDeDivisaoDeVotosRotulo").Should().BeFalse();
    }

    private static JsonObject Projetada(string etapa)
    {
        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao().Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, $"{{\"etapas\":[{etapa}]}}")).Value!;

        return documento["etapas"]![0]!.AsObject();
    }
}
