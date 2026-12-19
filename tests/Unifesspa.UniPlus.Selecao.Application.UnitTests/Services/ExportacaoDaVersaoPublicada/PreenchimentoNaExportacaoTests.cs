namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class PreenchimentoNaExportacaoTests
{
    [Fact]
    public void Projetar_PreenchimentoCompleto_PreservaOrdemEOmiteHashEVazios()
    {
        JsonObject documento = Projetar("""
            {"preenchimentoDasVagas":{"regraDeOcupacao":{"codigo":"A","versao":"v1","hash":"x"},
            "regraDoQuadroDeRemanejamento":{"codigo":"B","versao":"v1","hash":"x"},
            "regraDoMomentoDoRemanejamento":{"codigo":"C","versao":"v1","hash":"x"},
            "ordemDeOcupacao":["B","A"],"quadroDeRemanejamento":[{"modalidadeCodigo":"B","destinos":["A"]},{"modalidadeCodigo":"A","destinos":[]}]}}
            """);
        documento["preenchimentoDasVagas"]!.ToJsonString().Should().Be("""
            {"regraDeOcupacao":{"codigo":"A","versao":"v1"},"ordemDeOcupacao":["B","A"],"regraDoQuadroDeRemanejamento":{"codigo":"B","versao":"v1"},"quadroDeRemanejamento":[{"modalidadeCodigo":"B","destinos":["A"]},{"modalidadeCodigo":"A"}],"regraDoMomentoDoRemanejamento":{"codigo":"C","versao":"v1"}}
            """);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"preenchimentoDasVagas\":null}")]
    public void Projetar_PreenchimentoAusente_OmiteBloco(string congelado) =>
        Projetar(congelado).ContainsKey("preenchimentoDasVagas").Should().BeFalse();

    [Fact]
    public void Projetar_RemanejamentoAntigo_PreservaDestinosSemBlocoNovo()
    {
        JsonObject documento = Projetar("""{"ordemDeRemanejamento":{"presente":true,"regra":{"codigo":"R","versao":"v1"},"destinoFinalCodigo":"AC","ordens":[{"origem":"PCD","destinos":["AC"]}]}}""");
        documento.ContainsKey("preenchimentoDasVagas").Should().BeFalse();
        documento["ordemDeRemanejamento"]!["destinos"]![0]!["modalidadeDestinoCodigo"]!.GetValue<string>().Should().Be("AC");
    }

    [Fact]
    public void Projetar_MomentoNulo_OmiteMomento()
    {
        JsonObject documento = Projetar("""{"preenchimentoDasVagas":{"ordemDeOcupacao":["AC"],"regraDoMomentoDoRemanejamento":null}}""");
        documento["preenchimentoDasVagas"]!.AsObject().ContainsKey("regraDoMomentoDoRemanejamento").Should().BeFalse();
    }

    [Fact]
    public void Conferir_PreenchimentoMantidoOuAlterado_AceitaSomenteOMantido()
    {
        JsonObject original = Projetar("""{"preenchimentoDasVagas":{"ordemDeOcupacao":["AC"]}}""");
        JsonObject enviado = (JsonObject)original.DeepClone();
        FormaDoNo forma = new EsquemaDoDocumentoDaConfiguracao().Forma;
        AlteracoesAceitasNaRetificacao.Conferir(DiferencasDoDocumento.Entre(original, enviado, forma, PartesJaPublicadas.Nenhuma)).Should().BeEmpty();
        enviado["preenchimentoDasVagas"]!["ordemDeOcupacao"]![0] = "PCD";
        AlteracoesAceitasNaRetificacao.Conferir(DiferencasDoDocumento.Entre(original, enviado, forma, PartesJaPublicadas.Nenhuma)).Should().NotBeEmpty();
    }

    private static JsonObject Projetar(string congelado)
    {
        ProjecaoDaVersaoPublicada projecao = new(new EsquemaDoDocumentoDaConfiguracao(), NullLogger<ProjecaoDaVersaoPublicada>.Instance);
        return projecao.Projetar(new(Guid.NewGuid(), 1, DateTimeOffset.UnixEpoch, congelado)).Value!;
    }
}
