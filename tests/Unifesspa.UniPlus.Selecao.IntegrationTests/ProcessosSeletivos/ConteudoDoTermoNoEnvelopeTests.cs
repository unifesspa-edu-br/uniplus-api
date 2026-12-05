namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

public sealed class ConteudoDoTermoNoEnvelopeTests
{
    [Fact(DisplayName = "O conteúdo do termo publica nome, texto, base legal e resumo, e nada mais")]
    public void Canonicalizar_TermoExigido_PublicaConteudoDaVersao()
    {
        byte[] bytes = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(
            ExemploDeProcessoSeletivoEntrada.Entrada(ExemploDeProcessoSeletivoProcessoRico.ProcessoRico())).Bytes;
        JsonObject termo = JsonNode.Parse(bytes)!["formularios"]![0]!["termos"]![0]!.AsObject();

        termo.Select(static propriedade => propriedade.Key).Should().BeEquivalentTo(
            ["codigo", "ordem", "termoId", "versaoId", "termoCodigo", "versaoNumero", "nome", "texto", "baseLegal", "hashVersao", "exibicao", "obrigatoriedade"]);
    }
}
