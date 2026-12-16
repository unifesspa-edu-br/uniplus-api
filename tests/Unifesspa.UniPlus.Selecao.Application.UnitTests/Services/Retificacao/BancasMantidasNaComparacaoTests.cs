namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class BancasMantidasNaComparacaoTests
{
    [Theory]
    [InlineData("cronograma", "fases", "bancasRequeridas", "/cronograma/fases", null, true)]
    [InlineData("cronograma", "fases", "bancasRequeridas", "/cronograma/fases", true, false)]
    [InlineData("cronograma", "fases", "bancasRequeridas", "/cronograma/fases", true, null)]
    [InlineData("cronograma", "fases", "bancasRequeridas", "/cronograma/fases", false, null)]
    [InlineData(null, "etapas", "bancas", "/etapas", null, true)]
    [InlineData(null, "etapas", "bancas", "/etapas", true, false)]
    [InlineData(null, "etapas", "bancas", "/etapas", true, null)]
    [InlineData(null, "etapas", "bancas", "/etapas", false, null)]
    public void Entre_ImpedimentoDeBancaMantidaAlterado_IdentificaCampoEPosicao(string? grupo, string lista,
        string bancas, string bloco, bool? anterior, bool? enviado)
    {
        AlteracoesDoDocumento diferencas = DiferencasDoDocumento.Entre(
            (JsonObject)JsonNode.Parse(DocumentoComImpedimento(grupo, lista, bancas, anterior))!,
            (JsonObject)JsonNode.Parse(DocumentoComImpedimento(grupo, lista, bancas, enviado))!,
            new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        diferencas.Itens.Should().ContainSingle().Which.Should().Be(new AlteracoesDoDocumento.Alteracao(
            bloco, "lugar", $"{bancas}/banca/impedeQuemAvaliouDeJulgarORecurso",
            $"{bloco}/0/{bancas}/0/impedeQuemAvaliouDeJulgarORecurso", TipoDaAlteracao.CampoAlterado));
    }

    private static string DocumentoComImpedimento(string? grupo, string lista, string bancas, bool? impedimento)
    {
        string propriedade = impedimento is null ? string.Empty : $",\"impedeQuemAvaliouDeJulgarORecurso\":{impedimento.ToString()!.ToLowerInvariant()}";
        string conteudo = $$$"""{"{{{lista}}}":[{"chave":"lugar","{{{bancas}}}":[{"chave":"banca"{{{propriedade}}}}]}]}""";
        return grupo is null ? conteudo : $$$"""{"{{{grupo}}}":{{{conteudo}}}}""";
    }

    [Theory]
    [InlineData("cronograma", "fases", "bancasRequeridas", "/cronograma/fases")]
    [InlineData(null, "etapas", "bancas", "/etapas")]
    public void Entre_ItemIncluidoEmBancaMantida_IdentificaCampoEPosicao(string? grupo, string lista, string bancas, string bloco)
    {
        string anterior = DocumentoComItens(grupo, lista, bancas, "[]");
        string enviado = DocumentoComItens(grupo, lista, bancas, """[{"chave":"item","texto":"Conferir documento"}]""");
        AlteracoesDoDocumento diferencas = DiferencasDoDocumento.Entre((JsonObject)JsonNode.Parse(anterior)!,
            (JsonObject)JsonNode.Parse(enviado)!, new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        diferencas.Itens.Should().ContainSingle().Which.Should().Be(new AlteracoesDoDocumento.Alteracao(
            bloco, "lugar", $"{bancas}/banca/itensDeConferencia", $"{bloco}/0/{bancas}/0/itensDeConferencia/0", TipoDaAlteracao.ParteIncluida));
    }

    [Theory]
    [InlineData("""[{"chave":"item","texto":"Conferir documento"}]""", "[]", "", "", TipoDaAlteracao.ParteRetirada)]
    [InlineData("""[{"chave":"a","texto":"Primeiro"},{"chave":"b","texto":"Segundo"}]""", """[{"chave":"b","texto":"Segundo"},{"chave":"a","texto":"Primeiro"}]""", "", "", TipoDaAlteracao.OrdemAlterada)]
    [InlineData("""[{"chave":"item","texto":"Antes"}]""", """[{"chave":"item","texto":"Depois"}]""", "/item/texto", "/0/texto", TipoDaAlteracao.CampoAlterado)]
    [InlineData(null, """[{"chave":"item","texto":"Conferir"}]""", "", "/0", TipoDaAlteracao.ParteIncluida)]
    [InlineData("""[{"chave":"item","texto":"Conferir"}]""", null, "", "", TipoDaAlteracao.ParteRetirada)]
    public void Entre_ItensDeBancaMantidaAlterados_IdentificaCampoETipo(string? anterior, string? enviado,
        string caminho, string posicao, TipoDaAlteracao tipo)
    {
        ConferirItensAlterados("cronograma", "fases", "bancasRequeridas", "/cronograma/fases", anterior, enviado, (caminho, posicao, tipo));
        ConferirItensAlterados(null, "etapas", "bancas", "/etapas", anterior, enviado, (caminho, posicao, tipo));
    }

    [Fact]
    public void Entre_CondicoesVaziasEAusentes_NaoSaoDiferenca()
    {
        const string comVazio = """[{"chave":"item","texto":"Conferir","condicoes":[]}]""";
        const string semCondicoes = """[{"chave":"item","texto":"Conferir"}]""";
        ConferirSemDiferenca("cronograma", "fases", "bancasRequeridas", comVazio, semCondicoes);
        ConferirSemDiferenca(null, "etapas", "bancas", comVazio, semCondicoes);
    }

    private static void ConferirSemDiferenca(string? grupo, string lista, string bancas, string anterior, string enviado) =>
        DiferencasDoDocumento.Entre(
            (JsonObject)JsonNode.Parse(DocumentoComItens(grupo, lista, bancas, anterior))!,
            (JsonObject)JsonNode.Parse(DocumentoComItens(grupo, lista, bancas, enviado))!,
            new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma).Itens.Should().BeEmpty();

    private static void ConferirItensAlterados(string? grupo, string lista, string bancas, string bloco, string? anterior,
        string? enviado, (string Caminho, string Posicao, TipoDaAlteracao Tipo) esperado)
    {
        AlteracoesDoDocumento diferencas = DiferencasDoDocumento.Entre(
            (JsonObject)JsonNode.Parse(DocumentoComItens(grupo, lista, bancas, anterior))!,
            (JsonObject)JsonNode.Parse(DocumentoComItens(grupo, lista, bancas, enviado))!,
            new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        diferencas.Itens.Should().ContainSingle().Which.Should().Be(new AlteracoesDoDocumento.Alteracao(
            bloco, "lugar", $"{bancas}/banca/itensDeConferencia{esperado.Caminho}",
            $"{bloco}/0/{bancas}/0/itensDeConferencia{esperado.Posicao}", esperado.Tipo));
    }

    [Theory]
    [InlineData("cronograma", "fases", "bancasRequeridas", "/cronograma/fases")]
    [InlineData(null, "etapas", "bancas", "/etapas")]
    public void Entre_RegraDeBancaMantidaAlterada_IdentificaCampoEChaves(string? grupo, string lista, string bancas, string bloco)
    {
        string anterior = Documento(grupo, lista, bancas, "antes");
        string enviado = Documento(grupo, lista, bancas, "depois");
        AlteracoesDoDocumento diferencas = DiferencasDoDocumento.Entre((JsonObject)JsonNode.Parse(anterior)!,
            (JsonObject)JsonNode.Parse(enviado)!, new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        diferencas.Itens.Should().ContainSingle().Which.Should().Be(new AlteracoesDoDocumento.Alteracao(
            bloco, "lugar", $"{bancas}/banca/regraDeDeliberacao/modo", $"{bloco}/0/{bancas}/0/regraDeDeliberacao/modo", TipoDaAlteracao.CampoAlterado));
    }

    private static string Documento(string? grupo, string lista, string bancas, string modo)
    {
        string conteudo = $$$"""{"{{{lista}}}":[{"chave":"lugar","{{{bancas}}}":[{"chave":"banca","regraDeDeliberacao":{"modo":"{{{modo}}}"}}]}]}""";
        return grupo is null ? conteudo : $$$"""{"{{{grupo}}}":{{{conteudo}}}}""";
    }

    private static string DocumentoComItens(string? grupo, string lista, string bancas, string? itens)
    {
        string propriedade = itens is null ? string.Empty : $$$""", "itensDeConferencia":{{{itens}}}""";
        string conteudo = $$$"""{"{{{lista}}}":[{"chave":"lugar","{{{bancas}}}":[{"chave":"banca"{{{propriedade}}}}]}]}""";
        return grupo is null ? conteudo : $$$"""{"{{{grupo}}}":{{{conteudo}}}}""";
    }
}
