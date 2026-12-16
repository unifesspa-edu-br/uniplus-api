namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class BancaResponsavelDoProdutoNaComparacaoTests
{
    [Theory]
    [InlineData("""[{"atoCodigo":"RESULTADO"}]""", """[{"atoCodigo":"RESULTADO","bancaResponsavelChave":"banca-x"}]""", "publicacoesPrevistas/0/bancaResponsavelChave", "publicacoesPrevistas/0/bancaResponsavelChave")]
    [InlineData("""[{"atoCodigo":"RESULTADO","bancaResponsavelChave":"banca-x"}]""", """[{"atoCodigo":"RESULTADO","bancaResponsavelChave":"banca-y"}]""", "publicacoesPrevistas/0/bancaResponsavelChave", "publicacoesPrevistas/0/bancaResponsavelChave")]
    [InlineData("""[{"atoCodigo":"RESULTADO","bancaResponsavelChave":"banca-x"}]""", """[{"atoCodigo":"RESULTADO"}]""", "publicacoesPrevistas/0/bancaResponsavelChave", "publicacoesPrevistas/0/bancaResponsavelChave")]
    [InlineData("""[{"atoCodigo":"RESULTADO"}]""", """[{"atoCodigo":"RESULTADO"},{"atoCodigo":"RECURSO"}]""", "publicacoesPrevistas/1", "publicacoesPrevistas/1")]
    [InlineData("""[{"atoCodigo":"RESULTADO"},{"atoCodigo":"RECURSO"}]""", """[{"atoCodigo":"RESULTADO"}]""", "publicacoesPrevistas", "publicacoesPrevistas")]
    [InlineData("""[{"atoCodigo":"RESULTADO"}]""", """[{"atoCodigo":"RECURSO"}]""", "publicacoesPrevistas/0/atoCodigo", "publicacoesPrevistas/0/atoCodigo")]
    public void Entre_PublicacaoPrevistaAlterada_IdentificaCampoEPonteiro(string anterior, string enviado, string campo, string caminho)
    {
        ConferirAlteracao("fases", "/cronograma/fases", anterior, enviado, campo, caminho);
        ConferirAlteracao("etapas", "/etapas", anterior, enviado, campo, caminho);
    }

    private static void ConferirAlteracao(string lista, string bloco, string anterior, string enviado, string campo, string caminho)
    {
        AlteracoesDoDocumento diferencas = DiferencasDoDocumento.Entre(
            Documento(lista, anterior), Documento(lista, enviado),
            new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        diferencas.Itens.Should().ContainSingle().Which.Should().Be(new AlteracoesDoDocumento.Alteracao(
            bloco, "lugar", campo, $"{bloco}/0/{caminho}", TipoDaAlteracao.CampoAlterado));
    }

    private static JsonObject Documento(string lista, string publicacoes)
    {
        string conteudo = $$$"""{"{{{lista}}}":[{"chave":"lugar","publicacoesPrevistas":{{{publicacoes}}}}]}""";
        return JsonNode.Parse(lista == "fases" ? $$$"""{"cronograma":{{{conteudo}}}}""" : conteudo)!.AsObject();
    }
}
