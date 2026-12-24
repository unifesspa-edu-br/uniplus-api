namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Xunit;

/// <summary>
/// A unidade que cuida das bancas da etapa, lida do documento congelado: a que a etapa declara e, sem ela, a da fase. A leitura da
/// unidade da fase não muda com a declaração, e a declaração que não se lê interrompe a leitura.
/// </summary>
public sealed class UnidadeDasBancasNoEnvelopeTests
{
    private static readonly Guid Fase = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid Entrevista = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private static readonly Guid Analise = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid DaFase = Guid.Parse("44444444-4444-4444-8444-444444444444");
    private static readonly Guid Declarada = Guid.Parse("55555555-5555-4555-8555-555555555555");

    [Fact(DisplayName = "A etapa que declara a unidade a devolve com a fase; a outra etapa da fase segue a unidade da fase")]
    public void DaEtapa_ComDeclaracao_SoNaEtapaQueDeclara()
    {
        string congelado = Congelado(Unidade(Declarada));

        UnidadeDasBancasNoEnvelope.DaEtapa(congelado, Entrevista).Should().Be(new UnidadeDaFase(Fase, Declarada));
        UnidadeDasBancasNoEnvelope.DaEtapa(congelado, Analise).Should().Be(new UnidadeDaFase(Fase, DaFase));
    }

    [Fact(DisplayName = "A declaração da etapa não muda a unidade da fase, que decide a publicação")]
    public void FasesNoEnvelope_ComDeclaracao_ContinuaComAUnidadeDaFase()
    {
        string congelado = Congelado(Unidade(Declarada));

        FasesNoEnvelope.DaEtapa(congelado, Entrevista).Should().Be(new UnidadeDaFase(Fase, DaFase));
        FasesNoEnvelope.DaFase(congelado, Fase).Should().Be(new UnidadeDaFase(Fase, DaFase));
    }

    [Fact(DisplayName = "Sem declaração, a leitura é a mesma da unidade da fase")]
    public void DaEtapa_SemDeclaracao_IgualALeituraDaFase()
    {
        string congelado = Congelado();

        UnidadeDasBancasNoEnvelope.DaEtapa(congelado, Entrevista).Should().Be(FasesNoEnvelope.DaEtapa(congelado, Entrevista))
            .And.Be(new UnidadeDaFase(Fase, DaFase));
    }

    [Fact(DisplayName = "Sem versão vigente ou sem a etapa na versão, não há unidade")]
    public void DaEtapa_SemVersaoOuSemEtapa_Nulo()
    {
        UnidadeDasBancasNoEnvelope.DaEtapa(null, Entrevista).Should().BeNull();
        UnidadeDasBancasNoEnvelope.DaEtapa(Congelado(Unidade(Declarada)), Guid.CreateVersion7()).Should().BeNull();
    }

    [Fact(DisplayName = "A etapa que não está em fase alguma não tem unidade, mesmo declarando uma")]
    public void DaEtapa_EtapaSemFase_Nulo()
    {
        JsonObject versao = JsonNode.Parse(Congelado(Unidade(Declarada)))!.AsObject();
        versao["etapas"]![0]!["faseCodigo"] = null;

        UnidadeDasBancasNoEnvelope.DaEtapa(versao.ToJsonString(), Entrevista).Should().BeNull();
    }

    [Theory(DisplayName = "A declaração que não se lê interrompe a leitura, e não vale como ausência")]
    [InlineData("null")]
    [InlineData("\"CGA\"")]
    [InlineData("{}")]
    [InlineData("""{"origemId":"55555555-5555-4555-8555-555555555555"}""")]
    [InlineData("""{"origemId":null,"codigo":"UNIDADE","sigla":"UND","nome":"Unidade fictícia"}""")]
    [InlineData("""{"origemId":"sem-forma","codigo":"UNIDADE","sigla":"UND","nome":"Unidade fictícia"}""")]
    [InlineData("""{"origemId":"00000000-0000-0000-0000-000000000000","codigo":"UNIDADE","sigla":"UND","nome":"Unidade fictícia"}""")]
    public void DaEtapa_DeclaracaoForaDaForma_Lanca(string declaracao)
    {
        Action leitura = () => UnidadeDasBancasNoEnvelope.DaEtapa(ComDeclaracao(declaracao), Entrevista);

        leitura.Should().Throw<PayloadForaDoPerfilCanonicoException>();
    }

    private static string ComDeclaracao(string texto)
    {
        JsonObject versao = JsonNode.Parse(Congelado())!.AsObject();
        versao["etapas"]![0]!["unidadeDasBancas"] = JsonNode.Parse(texto);

        return versao.ToJsonString();
    }

    private static string Congelado(JsonObject? unidadeDaEntrevista = null)
    {
        JsonObject entrevista = Etapa(Entrevista, "Entrevista");
        if (unidadeDaEntrevista is not null)
        {
            entrevista["unidadeDasBancas"] = unidadeDaEntrevista;
        }

        return new JsonObject
        {
            ["etapas"] = new JsonArray(entrevista, Etapa(Analise, "Análise dos documentos")),
            ["cronogramaFases"] = new JsonObject { ["fases"] = new JsonArray(FaseDeHabilitacao()) },
        }.ToJsonString();
    }

    private static JsonObject Unidade(Guid origemId) =>
        new() { ["origemId"] = origemId, ["codigo"] = "UNIDADE", ["sigla"] = "UND", ["nome"] = "Unidade fictícia" };

    private static JsonObject Etapa(Guid id, string nome) =>
        new() { ["id"] = id, ["nome"] = nome, ["faseCodigo"] = "HABILITACAO", ["inicio"] = null, ["fim"] = null };

    private static JsonObject FaseDeHabilitacao() =>
        new()
        {
            ["id"] = Fase,
            ["tipoFaseOrigemId"] = Fase,
            ["codigo"] = "HABILITACAO",
            ["tipoFaseNome"] = "Habilitação",
            ["unidadeResponsavel"] = Unidade(DaFase),
            ["inicio"] = null,
            ["fim"] = null,
            ["coletaInscricao"] = false,
            ["ordem"] = 1,
            ["noMesmoMomentoDaAnterior"] = false,
            ["publicacoesPrevistas"] = new JsonArray(),
        };
}
