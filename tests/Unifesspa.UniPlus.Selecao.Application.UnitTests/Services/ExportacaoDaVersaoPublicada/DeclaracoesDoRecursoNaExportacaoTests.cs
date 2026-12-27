namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class DeclaracoesDoRecursoNaExportacaoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Projetar_DeclaracoesAusentes_OmiteCamposNaFaseENaEtapa(bool fase)
    {
        JsonObject documento = Projetar();
        JsonObject banca = Banca(documento, fase, 0);
        banca.Should().NotContainKey("criterioDeAtribuicaoDoRecurso").And.NotContainKey("bancaQueJulgaORecurso");
        banca.Should().NotContainKey("presidenciaPodeRedesignarAnalise").And.NotContainKey("presidenciaPodeRedesignarRecurso");
        documento["identificacao"]!.AsObject().Should().NotContainKey("tipoDeAtoDeReferenciaDaAnalise");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Projetar_RedesignacaoFalsa_PreservaValoresNaFaseENaEtapa(bool fase)
    {
        JsonObject banca = Banca(Projetar(), fase, 1);
        banca["presidenciaPodeRedesignarAnalise"]!.GetValue<bool>().Should().BeFalse();
        banca["presidenciaPodeRedesignarRecurso"]!.GetValue<bool>().Should().BeFalse();
        banca["criterioDeAtribuicaoDoRecurso"]!.GetValue<string>().Should().Be("SEM_PREFERENCIA");
        banca["bancaQueJulgaORecurso"]!.GetValue<string>().Should().Be("PROPRIA_BANCA");
    }

    private static JsonObject Banca(JsonObject documento, bool fase, int posicao) =>
        (fase ? documento["cronograma"]!["fases"]![0]!["bancasRequeridas"] : documento["etapas"]![0]!["bancas"])![posicao]!.AsObject();

    private static JsonObject Projetar()
    {
        const string bancas = """[{"chave":"a","criterioDeAtribuicaoDoRecurso":null,"presidenciaPodeRedesignarAnalise":null,"presidenciaPodeRedesignarRecurso":null,"bancaQueJulgaORecurso":null},{"chave":"b","criterioDeAtribuicaoDoRecurso":"SEM_PREFERENCIA","presidenciaPodeRedesignarAnalise":false,"presidenciaPodeRedesignarRecurso":false,"bancaQueJulgaORecurso":"PROPRIA_BANCA"}]""";
        string congelado = $$"""{"nome":"Processo","tipoDeAtoDeReferenciaDaAnalise":null,"cronogramaFases":{"fases":[{"chave":"fase","bancasRequeridas":{{bancas}}}]},"etapas":[{"chave":"etapa","bancas":{{bancas}}}]}""";
        ProjecaoDaVersaoPublicada projecao = new(new EsquemaDoDocumentoDaConfiguracao(), NullLogger<ProjecaoDaVersaoPublicada>.Instance);
        return projecao.Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado)).Value!;
    }
}
