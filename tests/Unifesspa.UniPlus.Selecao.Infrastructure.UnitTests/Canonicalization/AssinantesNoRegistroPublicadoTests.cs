namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AssinantesNoRegistroPublicadoTests
{
    [Fact]
    public void GravarESerLida_SemLista_OmiteERecuperaAusencia()
    {
        JsonObject item = Serializar(Fase(null));
        item.ContainsKey("assinantes").Should().BeFalse();
        LeitorEnvelope leitor = Ler(item, "0.0.63", out IReadOnlyList<FaseCronograma> fases);
        leitor.Falhou.Should().BeFalse();
        Serializar(fases.Single()).ContainsKey("assinantes").Should().BeFalse();
    }

    [Fact]
    public void GravarELer_Lista_PreservaOrdemELiteralidade()
    {
        string[] codigos = ["conta-e\u0301", "conta-é"];
        JsonObject documento = Documento(Serializar(Fase(codigos)));
        byte[] bytes = PerfilCanonicoV1.Instancia.Serializar(documento);
        EnvelopeCodec.Parsear(PerfilCanonicoV1.Instancia, bytes).IsSuccess.Should().BeTrue();
        JsonObject lido = JsonNode.Parse(bytes)!.AsObject();
        LeitorEnvelope leitor = new("0.0.63");
        FaseCronograma fase = LeituraDoCronograma.LerCronogramaFases(leitor, lido).Single();
        leitor.Falhou.Should().BeFalse();
        Codigos(Serializar(fase)).Should().Equal(codigos);
    }

    [Fact]
    public void Gravar_OrdemInvertida_MudaResumo()
    {
        JsonObject documento = Documento(Serializar(Fase(["primeiro", "segundo"])));
        byte[] primeira = PerfilCanonicoV1.Instancia.Serializar(documento);
        documento["cronogramaFases"]!["fases"]![0]!["assinantes"] = new JsonArray("segundo", "primeiro");
        byte[] segunda = PerfilCanonicoV1.Instancia.Serializar(documento);
        PerfilCanonicoV1.Instancia.HashHex(primeira).Should().NotBe(PerfilCanonicoV1.Instancia.HashHex(segunda));
    }

    [Fact]
    public void Serializar_TextosForaDaListaDaFase_NormalizaEmNfc()
    {
        JsonObject documento = Documento(Serializar(Fase(["e\u0301"])));
        documento["nome"] = "e\u0301";
        documento["outro"] = new JsonObject { ["assinantes"] = new JsonArray("e\u0301") };
        JsonObject lido = JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(documento))!.AsObject();
        lido["nome"]!.GetValue<string>().Should().Be("é");
        lido["outro"]!["assinantes"]![0]!.GetValue<string>().Should().Be("é");
        lido["cronogramaFases"]!["fases"]![0]!["assinantes"]![0]!.GetValue<string>().Should().Be("e\u0301");
    }

    [Fact]
    public void SerializarChave_ListaSolta_NormalizaEmNfc()
    {
        JsonArray lista = new("e\u0301");
        JsonNode.Parse(PerfilCanonicoV1.SerializarChave(lista))![0]!.GetValue<string>().Should().Be("é");
    }

    [Theory]
    [InlineData("null", "cronogramaFases.fases[0].assinantes")]
    [InlineData("[]", "cronogramaFases.fases[0].assinantes")]
    [InlineData("[1]", "cronogramaFases.fases[0].assinantes[0]")]
    [InlineData("[null]", "cronogramaFases.fases[0].assinantes[0]")]
    [InlineData("[\"\"]", "cronogramaFases.fases[0].assinantes[0]")]
    [InlineData("[\"  \"]", "cronogramaFases.fases[0].assinantes[0]")]
    [InlineData("[\" codigo\"]", "cronogramaFases.fases[0].assinantes[0]")]
    [InlineData("[\"codigo \"]", "cronogramaFases.fases[0].assinantes[0]")]
    public void Ler_ListaInvalida_RecusaORegistro(string lista, string caminho)
    {
        JsonObject item = Serializar(Fase(null));
        item["assinantes"] = JsonNode.Parse(lista);
        LeitorEnvelope leitor = Ler(item, "0.0.63", out _);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Code.Should().Be(ErrosCodecEnvelope.EnvelopeMalformado);
        leitor.Erro.Message.Should().Contain(caminho);
    }

    [Theory]
    [InlineData("0.0.59")]
    [InlineData("0.0.60")]
    [InlineData("0.0.61")]
    [InlineData("0.0.62")]
    public void Ler_ListaEmVersaoAnterior_RecusaChave(string versao)
    {
        JsonObject item = Serializar(Fase(null));
        if (versao == "0.0.59") item.Remove("etapaDePreAnaliseChave");
        item["assinantes"] = new JsonArray("pessoa");
        LeitorEnvelope leitor = Ler(item, versao, out _);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("assinantes").And.Contain("não pertence a esta versão");
    }

    private static FaseCronograma Fase(IReadOnlyList<string>? assinantes) => FaseCronograma.Reidratar(
        ChaveLocal.Criar("fase").Value, Guid.NewGuid(),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "SELECAO", OrigemDataFase.NoEdital, false, false, false, false),
        new DecisoesDeCronogramaDaFase(1, null, null, null), new PublicacoesDaFase([], null), [], assinantes);

    private static JsonObject Serializar(FaseCronograma fase) => SerializacaoDoCronograma.SerializarFase(fase, new([]));

    private static string[] Codigos(JsonObject fase) => [.. fase["assinantes"]!.AsArray().Select(static item => item!.GetValue<string>())];

    private static JsonObject Documento(JsonObject fase) => new()
    {
        ["cronogramaFases"] = new JsonObject { ["origemCandidatos"] = OrigemCandidatos.InscricaoPropria.Codigo(), ["fases"] = new JsonArray(fase) },
    };

    private static LeitorEnvelope Ler(JsonObject fase, string versao, out IReadOnlyList<FaseCronograma> fases)
    {
        LeitorEnvelope leitor = new(versao);
        byte[] bytes = PerfilCanonicoV1.Instancia.Serializar(Documento(fase));
        fases = LeituraDoCronograma.LerCronogramaFases(leitor, JsonNode.Parse(bytes)!.AsObject());
        return leitor;
    }
}
