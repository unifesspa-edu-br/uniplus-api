namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class BancasMantidasNaComparacaoTests
{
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
}
