namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class EsquemaDasDeclaracoesDaBancaTests
{
    [Theory]
    [InlineData("\"QUEM_AVALIOU\"", "\"PROPRIA_BANCA\"", "false")]
    [InlineData("\"SOMENTE_OUTRO_AVALIADOR\"", "\"OUTRA_BANCA_DA_ANALISE\"", "true")]
    [InlineData("\"SEM_PREFERENCIA\"", "null", "null")]
    public void Avaliar_DeclaracoesConhecidasOuNulas_Aceita(string criterio, string julgamento, string valor)
    {
        string banca = $$$"""{"chave":"banca","tipoBancaCodigo":"BANCA","criterioDeAtribuicaoDoRecurso":{{{criterio}}},"bancaQueJulgaORecurso":{{{julgamento}}},"presidenciaPodeRedesignarAnalise":{{{valor}}},"presidenciaPodeRedesignarRecurso":{{{valor}}}}""";
        string documento = $$$"""{"formato":"uniplus.selecao.configuracao","versaoFormato":1,"etapas":[{"chave":"etapa","bancas":[{{{banca}}}]}]}""";
        new EsquemaDoDocumentoDaConfiguracao().Avaliar(JsonNode.Parse(documento)!.AsObject()).Should().BeEmpty();
    }

    [Fact]
    public void Avaliar_DeclaracoesDesconhecidas_RecusaOsCampos()
    {
        string documento = """{"formato":"uniplus.selecao.configuracao","versaoFormato":1,"etapas":[{"chave":"etapa","bancas":[{"chave":"banca","tipoBancaCodigo":"BANCA","criterioDeAtribuicaoDoRecurso":"OUTRO","bancaQueJulgaORecurso":"OUTRA"}]}]}""";
        new EsquemaDoDocumentoDaConfiguracao().Avaliar(JsonNode.Parse(documento)!.AsObject()).Select(e => e.Field).Should().BeEquivalentTo(
            "/etapas/0/bancas/0/criterioDeAtribuicaoDoRecurso", "/etapas/0/bancas/0/bancaQueJulgaORecurso");
    }
}
