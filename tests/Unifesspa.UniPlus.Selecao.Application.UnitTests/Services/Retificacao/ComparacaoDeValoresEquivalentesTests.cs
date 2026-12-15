namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;
using AwesomeAssertions.Execution;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class ComparacaoDeValoresEquivalentesTests
{
    private static readonly VersaoConfiguracao Versao = VersaoConfiguracao.Abrir(
        Guid.NewGuid(), new DocumentoCongelado([1], "0.0.57", "canonical-json/sha256@v1", new string('a', 64)),
        Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);

    [Theory]
    [InlineData("{\"etapas\":[]}", "{}")]
    [InlineData("{\"classificacao\":null}", "{}")]
    [InlineData("{\"classificacao\":{}}", "{}")]
    [InlineData("{\"classificacao\":{\"regraCalculo\":{\"codigo\":null}}}", "{}")]
    [InlineData("{\"cronograma\":{\"fases\":[{\"chave\":\"fase\",\"inicio\":\"2027-01-12T02:59:59.000000Z\"}]} }", "{\"cronograma\":{\"fases\":[{\"chave\":\"fase\",\"inicio\":\"2027-01-12T02:59:59Z\"}]}}")]
    [InlineData("{\"classificacao\":{\"escalaNotaFinal\":400.0}}", "{\"classificacao\":{\"escalaNotaFinal\":400}}")]
    [InlineData("{\"classificacao\":{\"escalaNotaFinal\":1.50}}", "{\"classificacao\":{\"escalaNotaFinal\":1.5}}")]
    [InlineData("{\"etapas\":[{\"chave\":\"etapa\",\"peso\":null}]}", "{\"etapas\":[{\"chave\":\"etapa\"}]}")]
    [InlineData("{\"etapas\":[{\"chave\":\"etapa\",\"itensDeAvaliacao\":[]}]}", "{\"etapas\":[{\"chave\":\"etapa\"}]}")]
    public void Comparar_ValoresEquivalentes_NaoApontaDiferencasNosDoisSentidos(string primeiro, string segundo)
    {
        using AssertionScope escopo = new();
        Comparar(primeiro, segundo).Itens.Should().BeEmpty();
        Comparar(segundo, primeiro).Itens.Should().BeEmpty();
    }

    [Theory]
    [InlineData("{\"cronograma\":{\"fases\":[{\"chave\":\"fase\",\"inicio\":\"2027-01-12T02:59:59.000001Z\"}]}}", "{\"cronograma\":{\"fases\":[{\"chave\":\"fase\",\"inicio\":\"2027-01-12T02:59:59Z\"}]}}")]
    [InlineData("{\"classificacao\":{\"escalaNotaFinal\":400}}", "{\"classificacao\":{\"escalaNotaFinal\":401}}")]
    [InlineData("{\"etapas\":[{\"chave\":\"etapa\"}]}", "{\"etapas\":[]}")]
    [InlineData("{\"etapas\":[{\"chave\":\"etapa\"}]}", "{}")]
    [InlineData("{\"classificacao\":{\"regrasEliminacao\":[{}]}}", "{\"classificacao\":{\"regrasEliminacao\":[]}}")]
    [InlineData("{\"classificacao\":{\"regrasEliminacao\":[{}]}}", "{}")]
    public void Comparar_ValoresDiferentes_ApontaDiferencasNosDoisSentidos(string primeiro, string segundo)
    {
        using AssertionScope escopo = new();
        Comparar(primeiro, segundo).Itens.Should().NotBeEmpty();
        Comparar(segundo, primeiro).Itens.Should().NotBeEmpty();
    }

    [Fact]
    public void Comparar_ObjetoOmitidoComListaSemChave_ApontaOMesmoQueAListaVazia()
    {
        const string comLista = "{\"classificacao\":{\"regrasEliminacao\":[{}]}}";
        Resumo(Comparar(comLista, "{}")).Should().Equal(Resumo(Comparar(comLista, "{\"classificacao\":{\"regrasEliminacao\":[]}}")));
        Resumo(Comparar("{}", comLista)).Should().Equal(Resumo(Comparar("{\"classificacao\":{\"regrasEliminacao\":[]}}", comLista)));
    }

    [Theory]
    [InlineData("{\"etapas\":[{\"chave\":\"etapa\"}]}", "{}", TipoDaAlteracao.ParteRetirada)]
    [InlineData("{}", "{\"etapas\":[{\"chave\":\"etapa\"}]}", TipoDaAlteracao.ParteIncluida)]
    public void Comparar_ListaComChaveAusente_ApontaAParteIncluidaOuRetirada(string daBase, string enviado, TipoDaAlteracao esperado)
    {
        AlteracoesDoDocumento.Alteracao alteracao = Comparar(daBase, enviado).Itens.Should().ContainSingle().Subject;
        alteracao.Tipo.Should().Be(esperado);
        alteracao.Chave.Should().Be("etapa");
    }

    [Fact]
    public void Comparar_DocumentoEnviadoComValoresNormalizaveis_NaoAlteraDocumento()
    {
        JsonObject enviado = JsonNode.Parse("""{"etapas":[{"chave":"etapa","peso":null}],"classificacao":{"escalaNotaFinal":400.0},"cronograma":{"fases":[{"chave":"fase","inicio":"2027-01-12T02:59:59.000000Z"}]}}""")!.AsObject();
        string antes = enviado.ToJsonString();
        CriarComparacao("{}").Comparar(Versao, enviado);
        enviado.ToJsonString().Should().Be(antes);
    }

    private static IEnumerable<(TipoDaAlteracao Tipo, string Ponteiro)> Resumo(AlteracoesDoDocumento alteracoes) =>
        alteracoes.Itens.Select(static item => (item.Tipo, item.Ponteiro));

    private static AlteracoesDoDocumento Comparar(string daBase, string enviado) =>
        CriarComparacao(daBase).Comparar(Versao, JsonNode.Parse(enviado)!.AsObject());

    private static ComparacaoComAVersaoBase CriarComparacao(string daBase)
    {
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(_ => Result<JsonObject>.Success(JsonNode.Parse(daBase)!.AsObject()));
        return new(projecao, new EsquemaDoDocumentoDaConfiguracao());
    }
}
