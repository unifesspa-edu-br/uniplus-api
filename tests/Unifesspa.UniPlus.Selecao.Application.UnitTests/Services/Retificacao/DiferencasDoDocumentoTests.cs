namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class DiferencasDoDocumentoTests
{
    private const string Fases = "/cronograma/fases";

    [Fact]
    public void MotivoIncluido_IdentificaInclusaoDeMotivo()
    {
        JsonObject anterior = JsonNode.Parse("""{"motivosDeDecisao":[{"faseChave":"fase","tipoDeDecisaoCodigo":"TIPO","codigo":"ANTERIOR"}]}""")!.AsObject();
        JsonObject enviado = JsonNode.Parse("""{"motivosDeDecisao":[{"faseChave":"fase","tipoDeDecisaoCodigo":"TIPO","codigo":"ANTERIOR"},{"faseChave":"fase","tipoDeDecisaoCodigo":"TIPO","codigo":"NOVO","justificativaDaInclusao":"Justificativa"}]}""")!.AsObject();
        AlteracoesDoDocumento diferencas = DiferencasDoDocumento.Entre(anterior, enviado, new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        diferencas.IncluemMotivos.Should().BeTrue();
        AlteracoesAceitasNaRetificacao.Conferir(diferencas).Should().BeEmpty();
    }

    [Fact]
    public void BaseLegalIncluidaEmExigenciaMantida_NaoIdentificaExigenciaIncluida()
    {
        JsonObject anterior = (JsonObject)JsonNode.Parse("""{"documentosExigidos":{"exigencias":[{"chave":"documento","basesLegais":[]}]}}""")!;
        JsonObject enviado = (JsonObject)JsonNode.Parse("""{"documentosExigidos":{"exigencias":[{"chave":"documento","basesLegais":[{"referencia":"Norma"}]}]}}""")!;
        AlteracoesDoDocumento diferencas = DiferencasDoDocumento.Entre(anterior, enviado, new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        diferencas.Itens.Should().ContainSingle().Which.Should().Be(new AlteracoesDoDocumento.Alteracao(
            "/documentosExigidos/exigencias", "documento", "basesLegais/0", "/documentosExigidos/exigencias/0/basesLegais/0", TipoDaAlteracao.CampoAlterado));
        diferencas.ChavesDasExigencias(TipoDaAlteracao.ParteIncluida).Should().BeEmpty();
    }

    private static AlteracoesDoDocumento Entre(string daBase, string enviado) =>
        DiferencasDoDocumento.Entre((JsonObject)JsonNode.Parse(daBase)!, (JsonObject)JsonNode.Parse(enviado)!, EsquemaDoDocumentoDeTeste.Forma, PartesJaPublicadas.Nenhuma);

    private static string Fase(string chave, string inicio, string fim) => $$$"""{"chave":"{{{chave}}}","inicio":"{{{inicio}}}","fim":"{{{fim}}}"}""";

    private static string Cronograma(params string[] fases) => $$$"""{"cronograma":{"fases":[{{{string.Join(',', fases)}}}]}}""";

    [Fact(DisplayName = "Documentos iguais não têm diferença")]
    public void DocumentosIguais_SemDiferenca()
    {
        string documento = Cronograma(Fase("a", "2026-01-01", "2026-01-31"));

        Entre(documento, documento).Itens.Should().BeEmpty();
    }

    [Fact(DisplayName = "O fim mudado de uma fase é uma diferença do campo fim, na parte pela chave e no ponteiro do documento enviado")]
    public void FimMudado_DiferencaDoCampoNaParteDaChave()
    {
        AlteracoesDoDocumento alteracoes = Entre(
            Cronograma(Fase("a", "2026-01-01", "2026-01-31"), Fase("b", "2026-02-01", "2026-02-10")),
            Cronograma(Fase("a", "2026-01-01", "2026-01-31"), Fase("b", "2026-02-01", "2026-02-20")));

        alteracoes.Itens.Should().ContainSingle().Which.Should().Be(new AlteracoesDoDocumento.Alteracao(Fases, "b", "fim", $"{Fases}/1/fim", TipoDaAlteracao.CampoAlterado));
    }

    [Fact(DisplayName = "As partes se casam pela chave, e não pela posição: trocar a ordem das fases é uma diferença só, e o valor de cada fase é o dela")]
    public void PartesTrocadasDeLugar_CasamPelaChaveEReordenacaoEUmaDiferenca()
    {
        AlteracoesDoDocumento alteracoes = Entre(
            Cronograma(Fase("a", "2026-01-01", "2026-01-31"), Fase("b", "2026-02-01", "2026-02-10")),
            Cronograma(Fase("b", "2026-02-01", "2026-02-10"), Fase("a", "2026-01-01", "2026-01-31")));

        alteracoes.Itens.Should().ContainSingle().Which.Should().Be(new AlteracoesDoDocumento.Alteracao(Fases, null, null, Fases, TipoDaAlteracao.OrdemAlterada));
    }

    [Fact(DisplayName = "A fase retirada aponta a lista, e a fase incluída aponta o lugar dela")]
    public void FaseRetiradaEIncluida_ApontamAListaEOLugar()
    {
        AlteracoesDoDocumento alteracoes = Entre(
            Cronograma(Fase("a", "2026-01-01", "2026-01-31"), Fase("b", "2026-02-01", "2026-02-10")),
            Cronograma(Fase("a", "2026-01-01", "2026-01-31"), Fase("c", "2026-03-01", "2026-03-10")));

        alteracoes.Itens.Should().Equal(
            new AlteracoesDoDocumento.Alteracao(Fases, "c", null, $"{Fases}/1", TipoDaAlteracao.ParteIncluida),
            new AlteracoesDoDocumento.Alteracao(Fases, "b", null, Fases, TipoDaAlteracao.ParteRetirada));
    }

    [Fact(DisplayName = "O campo mudado dentro de um bloco sem chave diz o bloco e o caminho do valor")]
    public void ValorEmBlocoSemChave_DizOBlocoEOCaminho()
    {
        AlteracoesDoDocumento alteracoes = Entre("""{"classificacao":{"regra":{"codigo":"A"}}}""", """{"classificacao":{"regra":{"codigo":"B"}}}""");

        alteracoes.Itens.Should().ContainSingle().Which.Should().Be(
            new AlteracoesDoDocumento.Alteracao("/classificacao", null, "classificacao/regra/codigo", "/classificacao/regra/codigo", TipoDaAlteracao.CampoAlterado));
    }

    [Fact(DisplayName = "O bloco que o documento enviado traz a mais, ou retira, é uma diferença no ponto dele")]
    public void BlocoIncluidoOuRetirado_Diferenca()
    {
        Entre("""{"a":1}""", """{"a":1,"b":2}""").Itens.Should().ContainSingle().Which.Ponteiro.Should().Be("/b");
        Entre("""{"a":1,"b":2}""", """{"a":1}""").Itens.Should().ContainSingle().Which.Ponteiro.Should().Be("/b");
    }

    [Fact(DisplayName = "Itens de lista sem chave se comparam por posição: o item a mais e o item a menos são diferenças")]
    public void ListaSemChave_ComparaPorPosicao()
    {
        Entre("""{"x":[1,2]}""", """{"x":[1,2,3]}""").Itens.Should().ContainSingle().Which.Ponteiro.Should().Be("/x/2");
        Entre("""{"x":[1,2,3]}""", """{"x":[1,2]}""").Itens.Should().ContainSingle().Which.Ponteiro.Should().Be("/x");
        Entre("""{"x":[1,2]}""", """{"x":[1,9]}""").Itens.Should().ContainSingle().Which.Ponteiro.Should().Be("/x/1");
    }

    [Fact(DisplayName = "A diferença dentro de uma lista com chave aninhada em parte fica na parte de fora, com o caminho que passa pela chave de dentro")]
    public void ListaComChaveAninhada_FicaNaParteDeFora()
    {
        AlteracoesDoDocumento alteracoes = Entre(
            """{"etapas":[{"chave":"e","itens":[{"chave":"i","peso":1}]}]}""",
            """{"etapas":[{"chave":"e","itens":[{"chave":"i","peso":2}]}]}""");

        alteracoes.Itens.Should().ContainSingle().Which.Chave.Should().Be("e");
    }
}
