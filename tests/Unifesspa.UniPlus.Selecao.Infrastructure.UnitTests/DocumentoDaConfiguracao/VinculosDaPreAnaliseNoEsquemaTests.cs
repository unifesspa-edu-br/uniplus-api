namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Kernel.Results;

using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class VinculosDaPreAnaliseNoEsquemaTests
{
    private const string Cabecalho = "\"formato\": \"uniplus.selecao.configuracao\", \"versaoFormato\": 1";

    private static readonly EsquemaDoDocumentoDaConfiguracao Esquema = new();

    private static IReadOnlyList<FieldError> Avaliar(string resto) => Esquema.Avaliar(JsonNode.Parse($"{{ {Cabecalho}, {resto} }}")!.AsObject());

    [Fact]
    public void EtapasEFormularioComAsChaves_SaoValidos() =>
        Avaliar("""
            "etapas": [
              { "chave": "conferir", "faseProdutoraChave": "fase_habilitacao" },
              { "chave": "analise", "etapaDePreAnaliseChave": "conferir" }
            ],
            "formularios": [ { "codigo": "HABILITACAO", "paginas": [], "etapaProdutoraChave": "conferir" } ]
            """).Should().BeEmpty();

    [Theory]
    [InlineData("""{ "chave": "a", "faseProdutoraChave": "Fase Errada" }""", "/etapas/0/faseProdutoraChave")]
    [InlineData("""{ "chave": "a", "etapaProdutoraChave": 3 }""", "/etapas/0/etapaProdutoraChave")]
    [InlineData("""{ "chave": "a", "etapaDePreAnaliseChave": "ETAPA" }""", "/etapas/0/etapaDePreAnaliseChave")]
    public void EtapaComChaveForaDoFormato_RecusaNoCampo(string etapa, string caminho) =>
        Avaliar($"\"etapas\": [ {etapa} ]").Select(static causa => causa.Field).Should().Contain(caminho);

    [Theory]
    [InlineData("conferir", true)]
    [InlineData("ETAPA", false)]
    public void Fase_ConfereFormatoDaChave(string chave, bool valida)
    {
        IReadOnlyList<FieldError> erros = Avaliar($"\"cronograma\": {{ \"fases\": [ {{ \"chave\": \"fase\", \"tipoFaseCodigo\": \"INSCRICAO\", \"etapaDePreAnaliseChave\": \"{chave}\" }} ] }}");
        erros.Any(e => e.Field == "/cronograma/fases/0/etapaDePreAnaliseChave").Should().Be(!valida);
    }

    [Fact]
    public void FormularioComEtapaProdutoraForaDoFormato_RecusaNoCampo() =>
        Avaliar("""
            "formularios": [ { "codigo": "HABILITACAO", "paginas": [], "etapaProdutoraChave": "Etapa Errada" } ]
            """).Select(static causa => causa.Field).Should().Contain("/formularios/0/etapaProdutoraChave");
}
