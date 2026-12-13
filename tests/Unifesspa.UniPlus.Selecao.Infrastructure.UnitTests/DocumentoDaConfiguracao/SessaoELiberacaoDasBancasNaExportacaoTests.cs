namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

public sealed class SessaoELiberacaoDasBancasNaExportacaoTests
{
    [Theory]
    [InlineData("cronograma", "fases", "bancasRequeridas")]
    [InlineData("etapas", null, "bancas")]
    public void Projetar_PresencialComLiberacao_ExportaOsBlocosDoDocumento(string parte, string? fases, string bancas)
    {
        const string banca = """{"chave":"banca","codigo":"BANCA","formaDaSessao":"PRESENCIAL","localDaSessao":"Sala 3","enderecoInstitucionalDaSessao":null,"dataDeLiberacaoDaDeclaracao":"2027-02-01T03:00:00Z","contexto":{"formaDaSessaoRotulo":"Texto histórico"}}""";

        JsonObject projetada = Projetada(parte, fases, bancas, banca).AsObject();

        JsonNode.DeepEquals(projetada["formaDaSessao"], JsonNode.Parse("""{"forma":"PRESENCIAL","formaRotulo":"Texto histórico","local":"Sala 3"}""")).Should().BeTrue();
        JsonNode.DeepEquals(projetada["declaracaoDeParticipacao"], JsonNode.Parse("""{"liberacao":{"data":"2027-02-01T03:00:00Z"}}""")).Should().BeTrue();
        projetada.ContainsKey("localDaSessao").Should().BeFalse();
        projetada.ContainsKey("dataDeLiberacaoDaDeclaracao").Should().BeFalse();
    }

    [Fact]
    public void Projetar_Videoconferencia_ExportaOEnderecoSemLocal()
    {
        const string banca = """{"chave":"banca","codigo":"BANCA","formaDaSessao":"VIDEOCONFERENCIA","localDaSessao":null,"enderecoInstitucionalDaSessao":"https://sala.exemplo.test","dataDeLiberacaoDaDeclaracao":null}""";

        JsonObject projetada = Projetada("cronograma", "fases", "bancasRequeridas", banca).AsObject();

        JsonNode.DeepEquals(projetada["formaDaSessao"], JsonNode.Parse("""{"forma":"VIDEOCONFERENCIA","enderecoInstitucional":"https://sala.exemplo.test"}""")).Should().BeTrue();
        projetada.ContainsKey("declaracaoDeParticipacao").Should().BeFalse();
    }

    [Theory]
    [InlineData("""{"chave":"banca","codigo":"BANCA"}""")]
    [InlineData("""{"chave":"banca","codigo":"BANCA","formaDaSessao":null,"localDaSessao":null,"enderecoInstitucionalDaSessao":null,"dataDeLiberacaoDaDeclaracao":null}""")]
    public void Projetar_BancaSemSessaoNemLiberacao_NaoMostraOsBlocos(string banca)
    {
        JsonObject projetada = Projetada("cronograma", "fases", "bancasRequeridas", banca).AsObject();

        projetada.ContainsKey("formaDaSessao").Should().BeFalse();
        projetada.ContainsKey("declaracaoDeParticipacao").Should().BeFalse();
        projetada.ContainsKey("localDaSessao").Should().BeFalse();
    }

    private static JsonNode Projetada(string parte, string? fases, string bancas, string banca)
    {
        string lista = $"[{{\"chave\":\"parte\",\"{bancas}\":[{banca}]}}]";
        string congelado = fases is null ? $"{{\"etapas\":{lista}}}" : $"{{\"cronogramaFases\":{{\"fases\":{lista}}}}}";
        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao().Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado)).Value!;

        return fases is null ? documento[parte]![0]![bancas]![0]! : documento[parte]![fases]![0]![bancas]![0]!;
    }
}
