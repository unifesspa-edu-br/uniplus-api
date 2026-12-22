namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

public sealed class DistribuicaoDasBancasNaExportacaoTests
{
    [Theory]
    [InlineData("cronograma", "fases", "bancasRequeridas")]
    [InlineData("etapas", null, "bancas")]
    public void Projetar_BancaPublicadaComDistribuicao_ExportaOsValores(string parte, string? fases, string bancas)
    {
        string banca = """{"chave":"banca","codigo":"BANCA","limiteDeCadastrosPorAvaliador":3,"formaDeAtribuicaoAosAvaliadores":"AUTOMATICA","criterioDeAtribuicaoDoRecurso":"PREFERIR_QUEM_AVALIOU"}""";
        JsonNode bancaProjetada = Projetada(parte, fases, bancas, banca);

        bancaProjetada["limiteDeCadastrosPorAvaliador"]!.GetValue<int>().Should().Be(3);
        bancaProjetada["formaDeAtribuicaoAosAvaliadores"]!.GetValue<string>().Should().Be("AUTOMATICA");
        bancaProjetada["criterioDeAtribuicaoDoRecurso"]!.GetValue<string>().Should().Be("PREFERIR_QUEM_AVALIOU");
    }

    [Theory]
    [InlineData("cronograma", "fases", "bancasRequeridas", """{"chave":"banca","codigo":"BANCA"}""")]
    [InlineData("cronograma", "fases", "bancasRequeridas", """{"chave":"banca","codigo":"BANCA","limiteDeCadastrosPorAvaliador":null,"formaDeAtribuicaoAosAvaliadores":null,"criterioDeAtribuicaoDoRecurso":null}""")]
    [InlineData("etapas", null, "bancas", """{"chave":"banca","codigo":"BANCA"}""")]
    [InlineData("etapas", null, "bancas", """{"chave":"banca","codigo":"BANCA","limiteDeCadastrosPorAvaliador":null,"formaDeAtribuicaoAosAvaliadores":null,"criterioDeAtribuicaoDoRecurso":null}""")]
    public void Projetar_BancaPublicadaSemDistribuicao_NaoMostraOsCampos(string parte, string? fases, string bancas, string banca)
    {
        JsonObject projetada = Projetada(parte, fases, bancas, banca).AsObject();

        projetada.ContainsKey("limiteDeCadastrosPorAvaliador").Should().BeFalse();
        projetada.ContainsKey("formaDeAtribuicaoAosAvaliadores").Should().BeFalse();
        projetada.ContainsKey("criterioDeAtribuicaoDoRecurso").Should().BeFalse();
    }

    private static JsonNode Projetada(string parte, string? fases, string bancas, string banca)
    {
        string lista = $"[{{\"chave\":\"parte\",\"{bancas}\":[{banca}]}}]";
        string congelado = fases is null ? $"{{\"etapas\":{lista}}}" : $"{{\"cronogramaFases\":{{\"fases\":{lista}}}}}";
        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao().Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado)).Value!;

        return fases is null ? documento[parte]![0]![bancas]![0]! : documento[parte]![fases]![0]![bancas]![0]!;
    }
}
