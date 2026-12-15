namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

public sealed class BancasCitadasNaExportacaoTests
{
    private const string IdDaBanca = "11111111-1111-4111-8111-111111111111";

    [Theory]
    [InlineData("cronograma", "fases")]
    [InlineData("etapas", null)]
    public void Projetar_PublicacaoComBancasCitadas_ExportaSoAsChavesESemIdentificador(string parte, string? fases)
    {
        string publicacao = """{"id":"IDDABANCA","atoCodigo":"RESULTADO","papel":null,"bancaResponsavelChave":"resp","bancaResponsavelId":"IDDABANCA","bancasQuePublicam":[{"chave":"b","id":"IDDABANCA"},{"chave":"a","id":null}]}""".Replace("IDDABANCA", IdDaBanca, StringComparison.Ordinal);

        JsonNode exportada = Exportada(parte, fases, publicacao);

        exportada["bancaResponsavelChave"]!.GetValue<string>().Should().Be("resp");
        JsonNode.DeepEquals(exportada["bancasQuePublicamChaves"], JsonNode.Parse("""["b","a"]""")).Should().BeTrue();
        exportada.AsObject().ContainsKey("bancaResponsavelId").Should().BeFalse();
        exportada.AsObject().ContainsKey("bancasQuePublicam").Should().BeFalse();
        exportada.ToJsonString().Should().NotContain(IdDaBanca);
    }

    [Theory]
    [InlineData("""{"id":"11111111-1111-4111-8111-111111111111","atoCodigo":"RESULTADO","papel":null}""")]
    [InlineData("""{"id":"11111111-1111-4111-8111-111111111111","atoCodigo":"RESULTADO","papel":null,"bancaResponsavelChave":null,"bancaResponsavelId":null,"bancasQuePublicam":[]}""")]
    public void Projetar_PublicacaoSemBancaCitada_ExportaSemOsCampos(string publicacao)
    {
        JsonObject exportada = Exportada("cronograma", "fases", publicacao).AsObject();

        exportada.ContainsKey("bancaResponsavelChave").Should().BeFalse();
        exportada.ContainsKey("bancasQuePublicamChaves").Should().BeFalse();
        exportada.ContainsKey("bancaResponsavelId").Should().BeFalse();
    }

    [Fact]
    public void Projetar_BancaSemItens_ExportaSemAListaDeItens()
    {
        const string banca = """{"chave":"banca","codigo":"BANCA","filtroDeModalidadesDeclarado":false,"modalidadesDaConvocacao":[],"itensDeConferencia":[]}""";

        JsonObject exportada = ExportadaDaBanca(banca).AsObject();

        exportada.ContainsKey("itensDeConferencia").Should().BeFalse();
        exportada.ContainsKey("modalidadesDaConvocacao").Should().BeFalse();
        exportada.ContainsKey("filtroDeModalidadesDeclarado").Should().BeFalse();
    }

    [Fact]
    public void Projetar_CondicoesDosItens_ConservaEstadosNoDocumento()
    {
        const string banca = """
            {"chave":"banca","codigo":"BANCA","itensDeConferencia":[
              {"chave":"a","texto":"A","condicoes":null},
              {"chave":"b","texto":"B","condicoes":[]},
              {"chave":"c","texto":"C","condicoes":[[{"codigoDoDado":"X","operador":"IGUAL","valor":true}]]}]}
            """;
        JsonArray itens = ExportadaDaBanca(banca)["itensDeConferencia"]!.AsArray();
        itens[0]!.AsObject().ContainsKey("condicoes").Should().BeFalse();
        itens[1]!.AsObject().ContainsKey("condicoes").Should().BeFalse();
        itens[2]!["condicoes"]![0]![0]!["valor"]!.GetValue<bool>().Should().BeTrue();
    }

    private static JsonNode ExportadaDaBanca(string banca)
    {
        string congelado = "{\"cronogramaFases\":{\"fases\":[{\"chave\":\"parte\",\"bancasRequeridas\":[" + banca + "]}]}}";
        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao().Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado)).Value!;

        return documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!;
    }

    private static JsonNode Exportada(string parte, string? fases, string publicacao)
    {
        string lista = "[{\"chave\":\"parte\",\"publicacoesPrevistas\":[" + publicacao + "]}]";
        string atos = "\"tiposDeAto\":[{\"codigo\":\"RESULTADO\",\"nome\":\"Resultado\"}]";
        string congelado = fases is null
            ? "{" + atos + ",\"etapas\":" + lista + "}"
            : "{" + atos + ",\"cronogramaFases\":{\"fases\":" + lista + "}}";
        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao().Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado)).Value!;

        return fases is null ? documento[parte]![0]!["publicacoesPrevistas"]![0]! : documento[parte]![fases]![0]!["publicacoesPrevistas"]![0]!;
    }
}
