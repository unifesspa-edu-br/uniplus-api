namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Rascunhos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DeclaracoesDasBancasNoRascunhoTests
{
    private static readonly string[] Campos = ["criterioDeAtribuicaoDoRecurso", "bancaQueJulgaORecurso", "presidenciaPodeRedesignarAnalise", "presidenciaPodeRedesignarRecurso"];

    [Fact]
    public async Task ExportarEGravar_CadaCampoOmitido_RetiraODoRascunho()
    {
        foreach (string campo in Campos) await ConferirRetiradaAsync(campo);
    }

    private static async Task ConferirRetiradaAsync(string campo)
    {
        CenarioDoRascunho cenario = new();
        const string documento = """{"cronograma":{"fases":[{"bancasRequeridas":[{"criterioDeAtribuicaoDoRecurso":"QUEM_AVALIOU","bancaQueJulgaORecurso":"PROPRIA_BANCA","presidenciaPodeRedesignarAnalise":true,"presidenciaPodeRedesignarRecurso":false}]}]}}""";
        RascunhoDeProcessoSeletivo rascunho = cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento);
        JsonObject exportado = await cenario.Exportacao.ExportarAsync(rascunho, CancellationToken.None);
        exportado.Remove("id");
        exportado["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!.AsObject().Remove(campo).Should().BeTrue();
        rascunho.Substituir(DocumentoDoRascunho.Criar(exportado.ToJsonString(), null).Value!, rascunho.UnidadeAdministradoraOrigemId, CenarioDoRascunho.Precondicao(rascunho)).IsSuccess.Should().BeTrue();
        JsonObject banca = (await cenario.Exportacao.ExportarAsync(rascunho, CancellationToken.None))["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!.AsObject();
        banca.ContainsKey(campo).Should().BeFalse();
        foreach (string mantido in Campos.Where(c => c != campo)) banca.ContainsKey(mantido).Should().BeTrue();
    }
    [Theory]
    [InlineData("QUEM_AVALIOU", "PROPRIA_BANCA", false)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", "OUTRA_BANCA_DA_ANALISE", true)]
    [InlineData("SEM_PREFERENCIA", "PROPRIA_BANCA", true)]
    public async Task ExportarEGravar_DeclaracoesNasDuasBancas_ConservaOsValores(string criterio, string julgamento, bool valor)
    {
        CenarioDoRascunho cenario = new();
        string banca = $$$"""{"criterioDeAtribuicaoDoRecurso":"{{{criterio}}}","bancaQueJulgaORecurso":"{{{julgamento}}}","presidenciaPodeRedesignarAnalise":{{{valor.ToString().ToLowerInvariant()}}},"presidenciaPodeRedesignarRecurso":{{{valor.ToString().ToLowerInvariant()}}}}""";
        RascunhoDeProcessoSeletivo rascunho = cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, $$$"""{"cronograma":{"fases":[{"bancasRequeridas":[{{{banca}}}]}]},"etapas":[{"bancas":[{{{banca}}}]}]}""");
        JsonObject exportado = await cenario.Exportacao.ExportarAsync(rascunho, CancellationToken.None);
        exportado.Remove("id");
        DocumentoDoRascunho documento = DocumentoDoRascunho.Criar(exportado.ToJsonString(), null).Value!;
        rascunho.Substituir(documento, rascunho.UnidadeAdministradoraOrigemId, CenarioDoRascunho.Precondicao(rascunho)).IsSuccess.Should().BeTrue();
        JsonObject novamente = await cenario.Exportacao.ExportarAsync(rascunho, CancellationToken.None);
        Conferir(novamente["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!, criterio, julgamento, valor);
        Conferir(novamente["etapas"]![0]!["bancas"]![0]!, criterio, julgamento, valor);
    }

    [Fact]
    public async Task ExportarEGravar_DeclaracoesAusentesOuNulas_ConservaAIndefinicao()
    {
        CenarioDoRascunho cenario = new();
        RascunhoDeProcessoSeletivo rascunho = cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, """{"cronograma":{"fases":[{"bancasRequeridas":[{"presidenciaPodeRedesignarAnalise":null}]}]}}""");
        JsonObject exportado = await cenario.Exportacao.ExportarAsync(rascunho, CancellationToken.None);
        exportado.Remove("id");
        rascunho.Substituir(DocumentoDoRascunho.Criar(exportado.ToJsonString(), null).Value!, rascunho.UnidadeAdministradoraOrigemId, CenarioDoRascunho.Precondicao(rascunho)).IsSuccess.Should().BeTrue();
        JsonObject banca = (await cenario.Exportacao.ExportarAsync(rascunho, CancellationToken.None))["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!.AsObject();
        banca["presidenciaPodeRedesignarAnalise"].Should().BeNull();
        banca.ContainsKey("presidenciaPodeRedesignarRecurso").Should().BeFalse();
        banca.ContainsKey("criterioDeAtribuicaoDoRecurso").Should().BeFalse();
        banca.ContainsKey("bancaQueJulgaORecurso").Should().BeFalse();
    }

    private static void Conferir(JsonNode banca, string criterio, string julgamento, bool valor)
    {
        banca["criterioDeAtribuicaoDoRecurso"]!.GetValue<string>().Should().Be(criterio);
        banca["bancaQueJulgaORecurso"]!.GetValue<string>().Should().Be(julgamento);
        banca["presidenciaPodeRedesignarAnalise"]!.GetValue<bool>().Should().Be(valor);
        banca["presidenciaPodeRedesignarRecurso"]!.GetValue<bool>().Should().Be(valor);
    }
}
