namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

public sealed class RotuloDaDistribuicaoNaExportacaoTests
{
    [Theory]
    [InlineData("cronograma", "fases", "bancasRequeridas")]
    [InlineData("etapas", null, "bancas")]
    public void Projetar_RotuloCongelado_UsaTextoPublicado(string parte, string? fases, string bancas)
    {
        const string banca = """{"chave":"banca","codigo":"BANCA","formaDeAtribuicaoAosAvaliadores":"MANUAL","criterioDeAtribuicaoDoRecurso":"SEM_PREFERENCIA","contexto":{"formaDeAtribuicaoAosAvaliadoresRotulo":"Texto histórico","criterioDeAtribuicaoDoRecursoRotulo":"Critério histórico"}}""";
        string lista = $"[{{\"chave\":\"parte\",\"{bancas}\":[{banca}]}}]";
        string congelado = fases is null ? $"{{\"etapas\":{lista}}}" : $"{{\"cronogramaFases\":{{\"fases\":{lista}}}}}";
        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao().Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado)).Value!;
        JsonNode projetada = fases is null ? documento[parte]![0]![bancas]![0]! : documento[parte]![fases]![0]![bancas]![0]!;
        projetada["formaDeAtribuicaoAosAvaliadoresRotulo"]!.GetValue<string>().Should().Be("Texto histórico");
        projetada["criterioDeAtribuicaoDoRecurso"]!.GetValue<string>().Should().Be("SEM_PREFERENCIA");
        projetada["criterioDeAtribuicaoDoRecursoRotulo"]!.GetValue<string>().Should().Be("Critério histórico");
    }
}
