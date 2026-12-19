namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;
using AwesomeAssertions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class PreenchimentoPublicadoTests
{
    [Fact]
    public void Ler_BlocoCompleto_PreservaOrdemEReferencias()
    {
        JsonObject bloco = Bloco();
        LeitorEnvelope leitor = new("0.0.65");
        PreenchimentoDasVagas? preenchimento = LeituraDoPreenchimentoPublicado.Ler(leitor, new JsonObject { ["preenchimentoDasVagas"] = bloco.DeepClone() });
        leitor.Falhou.Should().BeFalse();
        JsonNode.DeepEquals(SerializacaoDoPreenchimentoDasVagas.Serializar(preenchimento), bloco).Should().BeTrue();
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    public void Ler_DestinosNulosOuVazios_Recusa(string json)
    {
        JsonObject bloco = Bloco();
        bloco["quadroDeRemanejamento"]![0]!["destinos"] = JsonNode.Parse(json);
        LeitorEnvelope leitor = new("0.0.65");
        LeituraDoPreenchimentoPublicado.Ler(leitor, new JsonObject { ["preenchimentoDasVagas"] = bloco });
        leitor.Falhou.Should().BeTrue();
    }

    [Fact]
    public void Serializar_SemPreenchimento_RetornaNulo() =>
        SerializacaoDoPreenchimentoDasVagas.Serializar(null).Should().BeNull();

    internal static JsonObject Bloco() => new()
    {
        ["regraDeOcupacao"] = Regra("OCUPACAO_LEI_12711"),
        ["regraDoQuadroDeRemanejamento"] = Regra("QUADRO_REMANEJAMENTO_LEI_12711"),
        ["regraDoMomentoDoRemanejamento"] = null,
        ["ordemDeOcupacao"] = new JsonArray("AC", "PPI"),
        ["quadroDeRemanejamento"] = new JsonArray(new JsonObject { ["modalidadeCodigo"] = "PPI", ["destinos"] = new JsonArray("AC") }, new JsonObject { ["modalidadeCodigo"] = "AC" }),
    };

    private static JsonObject Regra(string codigo) => new() { ["codigo"] = codigo, ["versao"] = "v1", ["hash"] = new string('a', 64) };
}
