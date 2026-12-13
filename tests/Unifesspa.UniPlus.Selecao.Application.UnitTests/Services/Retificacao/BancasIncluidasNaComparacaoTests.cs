namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class BancasIncluidasNaComparacaoTests
{
    [Theory]
    [InlineData("cronograma", "fases", "bancasRequeridas")]
    [InlineData(null, "etapas", "bancas")]
    public void Comparar_BancaIncluidaEmParteExistente_IdentificaListaDaBanca(string? grupo, string lista, string bancas)
    {
        string parte = $$$"""{"chave":"existente","{{{bancas}}}":[]} """;
        string comBanca = $$$"""{"chave":"existente","{{{bancas}}}":[{"chave":"nova"}]} """;
        string conteudo = $$$"""{"{{{lista}}}":[{{{parte}}}]}""";
        string alterado = $$$"""{"{{{lista}}}":[{{{comBanca}}}]}""";
        JsonObject anterior = (JsonObject)JsonNode.Parse(grupo is null ? conteudo : $$$"""{"{{{grupo}}}":{{{conteudo}}}}""")!;
        JsonObject enviado = (JsonObject)JsonNode.Parse(grupo is null ? alterado : $$$"""{"{{{grupo}}}":{{{alterado}}}}""")!;
        AlteracoesDoDocumento diferencas = DiferencasDoDocumento.Entre(anterior, enviado, new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        diferencas.IncluemPartes.Should().BeTrue();
        AlteracoesAceitasNaRetificacao.Conferir(diferencas).Should().BeEmpty();
        string bloco = grupo is null ? "/etapas" : "/cronograma/fases";
        diferencas.Itens.Should().ContainSingle().Which.Should().Be(new AlteracoesDoDocumento.Alteracao(
            bloco, "existente", bancas, $"{bloco}/0/{bancas}/0", TipoDaAlteracao.ParteIncluida));
    }

    [Theory]
    [InlineData("""{"cronograma":{"fases":[{"chave":"f","bancasRequeridas":[{"chave":"b","nome":"antes"}]}]}}""", """{"cronograma":{"fases":[{"chave":"f","bancasRequeridas":[{"chave":"b","nome":"depois"}]}]}}""")]
    [InlineData("""{"etapas":[{"chave":"e","bancas":[{"chave":"b","nome":"antes"}]}]}""", """{"etapas":[{"chave":"e","bancas":[{"chave":"b","nome":"depois"}]}]}""")]
    public void Comparar_CampoDeBancaExistente_Recusa(string anterior, string enviado)
    {
        AlteracoesDoDocumento diferencas = DiferencasDoDocumento.Entre((JsonObject)JsonNode.Parse(anterior)!,
            (JsonObject)JsonNode.Parse(enviado)!, new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        diferencas.IncluemPartes.Should().BeFalse();
        AlteracoesAceitasNaRetificacao.Conferir(diferencas).Should().ContainSingle()
            .Which.Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }
}
