namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class CoberturaDoCalendarioNoDocumentoPublicadoTests
{
    [Fact]
    public void LerCalendarioDiasUteis_CoberturaAtual_PreservaDatasEAlteraHash()
    {
        JsonObject documento = Documento();
        LeitorEnvelope leitor = new();
        CalendarioDiasUteisCongelado calendario = LeituraDoCalendario.LerCalendarioDiasUteis(leitor, documento, [], [])!;
        leitor.Falhou.Should().BeFalse();
        JsonObject reescrito = SerializacaoDoEdital.SerializarCalendarioDiasUteis(calendario);
        byte[] bytes = PerfilCanonicoV1.Instancia.Serializar(reescrito);
        Encoding.UTF8.GetString(bytes).Should().Contain("2026-01-01").And.Contain("2026-12-31");
        JsonNode.DeepEquals(documento["calendarioDiasUteis"], reescrito).Should().BeTrue();
        reescrito["fimDaCobertura"] = "2026-12-30";
        PerfilCanonicoV1.Instancia.HashHex(bytes).Should().NotBe(PerfilCanonicoV1.Instancia.HashHex(PerfilCanonicoV1.Instancia.Serializar(reescrito)));
    }

    [Fact]
    public void LerCalendarioDiasUteis_Versao0063SemCobertura_DevolveCoberturaNula()
    {
        JsonObject documento = Documento();
        documento["calendarioDiasUteis"]!.AsObject().Remove("inicioDaCobertura");
        documento["calendarioDiasUteis"]!.AsObject().Remove("fimDaCobertura");
        LeitorEnvelope leitor = new("0.0.63");
        CalendarioDiasUteisCongelado calendario = LeituraDoCalendario.LerCalendarioDiasUteis(leitor, documento, [], [])!;
        leitor.Falhou.Should().BeFalse();
        calendario.Cobertura.Should().BeNull();
        PerfilCanonicoV1.Instancia.Serializar(SerializacaoDoEdital.SerializarCalendarioDiasUteis(calendario))
            .Should().Equal(PerfilCanonicoV1.Instancia.Serializar(documento["calendarioDiasUteis"]!.AsObject()));
    }

    [Theory]
    [InlineData("inicioDaCobertura")]
    [InlineData("fimDaCobertura")]
    public void LerCalendarioDiasUteis_ChaveDeCoberturaAusente_Recusa(string chave)
    {
        JsonObject documento = Documento();
        documento["calendarioDiasUteis"]!.AsObject().Remove(chave);
        LeitorEnvelope leitor = new();
        LeituraDoCalendario.LerCalendarioDiasUteis(leitor, documento, [], []);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave).And.Contain("ausente");
    }

    [Fact]
    public void LerCalendarioDiasUteis_CoberturaInvertida_Recusa()
    {
        JsonObject documento = Documento();
        documento["calendarioDiasUteis"]!["inicioDaCobertura"] = "2027-01-01";
        LeitorEnvelope leitor = new();
        LeituraDoCalendario.LerCalendarioDiasUteis(leitor, documento, [], []);
        leitor.Erro.Message.Should().Contain("cobertura invertida");
    }

    [Fact]
    public void LerCalendarioDiasUteis_DiaForaDaCobertura_Recusa()
    {
        JsonObject documento = Documento();
        documento["calendarioDiasUteis"]!["fimDaCobertura"] = "2026-01-02";
        LeitorEnvelope leitor = new();
        LeituraDoCalendario.LerCalendarioDiasUteis(leitor, documento, [], []);
        leitor.Falhou.Should().BeTrue();
    }

    private static JsonObject Documento() => new()
    {
        ["calendarioDiasUteis"] = new JsonObject
        {
            ["presente"] = true,
            ["origemId"] = "11111111-1111-1111-1111-111111111111",
            ["versaoDoCalendario"] = "2026",
            ["inicioDaCobertura"] = "2026-01-01",
            ["fimDaCobertura"] = "2026-12-31",
            ["diasNaoUteis"] = new JsonArray(new JsonObject { ["data"] = "2026-11-25", ["abrangencia"] = "NACIONAL", ["municipioIbge"] = null, ["municipioNome"] = null, ["uf"] = null, ["contexto"] = new JsonObject { ["abrangenciaRotulo"] = "Nacional" } })
        }
    };
}
