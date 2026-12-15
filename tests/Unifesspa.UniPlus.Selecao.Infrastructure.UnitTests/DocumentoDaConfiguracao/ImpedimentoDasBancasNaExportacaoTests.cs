namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

public sealed class ImpedimentoDasBancasNaExportacaoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Projetar_ImpedimentoDeclarado_ExportaTrue(bool fase)
    {
        JsonObject banca = Projetar(fase, ",\"impedeQuemAvaliouDeJulgarORecurso\":true");

        banca["impedeQuemAvaliouDeJulgarORecurso"]!.GetValue<bool>().Should().BeTrue();
    }

    [Theory]
    [InlineData(true, ",\"impedeQuemAvaliouDeJulgarORecurso\":null")]
    [InlineData(false, ",\"impedeQuemAvaliouDeJulgarORecurso\":null")]
    [InlineData(true, "")]
    [InlineData(false, "")]
    public void Projetar_ImpedimentoNuloOuAusente_OmiteAChave(bool fase, string declaracao)
    {
        JsonObject banca = Projetar(fase, declaracao);

        banca.ContainsKey("impedeQuemAvaliouDeJulgarORecurso").Should().BeFalse();
    }

    private static JsonObject Projetar(bool fase, string declaracao)
    {
        string banca = $"{{\"chave\":\"banca\",\"codigo\":\"BANCA\"{declaracao}}}";
        string congelado = fase
            ? $"{{\"cronogramaFases\":{{\"fases\":[{{\"chave\":\"fase\",\"bancasRequeridas\":[{banca}]}}]}}}}"
            : $"{{\"etapas\":[{{\"chave\":\"etapa\",\"bancas\":[{banca}]}}]}}";
        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao()
            .Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado)).Value!;

        return fase ? documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!.AsObject()
            : documento["etapas"]![0]!["bancas"]![0]!.AsObject();
    }
}
