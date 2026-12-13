namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class OrdemDasPartesIncluidasTests
{
    [Theory]
    [InlineData("{\"cronograma\":{\"fases\":[{\"chave\":\"a\"},{\"chave\":\"nova\"},{\"chave\":\"b\"}]}}", false)]
    [InlineData("{\"cronograma\":{\"fases\":[{\"chave\":\"b\"},{\"chave\":\"nova\"},{\"chave\":\"a\"}]}}", true)]
    public void Comparar_InclusaoEntreFases_ObservaOrdemRelativa(string texto, bool trocadas)
    {
        JsonObject anterior = JsonNode.Parse("{\"cronograma\":{\"fases\":[{\"chave\":\"a\"},{\"chave\":\"b\"}]}}")!.AsObject();
        AlteracoesDoDocumento diferencas = DiferencasDoDocumento.Entre(anterior, JsonNode.Parse(texto)!.AsObject(), EsquemaDoDocumentoDeTeste.Forma, PartesJaPublicadas.Nenhuma);
        diferencas.Itens.Any(item => item.Tipo == TipoDaAlteracao.OrdemAlterada).Should().Be(trocadas);
        AlteracoesAceitasNaRetificacao.Conferir(diferencas).Count.Should().Be(trocadas ? 1 : 0);
    }
}
