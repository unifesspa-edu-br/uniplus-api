namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

public sealed class DeclaracoesDaVersao0068NaExportacaoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Projetar_BancaComDeclaracoes_ConservaOsValores(bool fase)
    {
        const string banca = """{"chave":"banca","codigo":"BANCA","criterioDeAtribuicaoDoRecurso":"QUEM_AVALIOU","presidenciaPodeRedesignarAnalise":false,"presidenciaPodeRedesignarRecurso":true,"bancaQueJulgaORecurso":"PROPRIA_BANCA"}""";
        string parte = fase ? $"\"cronogramaFases\":{{\"fases\":[{{\"chave\":\"fase\",\"bancasRequeridas\":[{banca}]}}]}}" : $"\"etapas\":[{{\"chave\":\"etapa\",\"bancas\":[{banca}]}}]";
        string congelado = $"{{\"tipoDeAtoDeReferenciaDaAnalise\":\"RESULTADO\",{parte}}}";
        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao().Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado)).Value!;
        JsonNode projetada = fase ? documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]! : documento["etapas"]![0]!["bancas"]![0]!;
        documento["identificacao"]!["tipoDeAtoDeReferenciaDaAnalise"]!.GetValue<string>().Should().Be("RESULTADO");
        projetada["criterioDeAtribuicaoDoRecurso"]!.GetValue<string>().Should().Be("QUEM_AVALIOU");
        projetada["presidenciaPodeRedesignarAnalise"]!.GetValue<bool>().Should().BeFalse();
        projetada["presidenciaPodeRedesignarRecurso"]!.GetValue<bool>().Should().BeTrue();
        projetada["bancaQueJulgaORecurso"]!.GetValue<string>().Should().Be("PROPRIA_BANCA");
    }
}
