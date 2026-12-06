namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Contratos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Contratos.ContratoDaConfiguracao;

public sealed class TiposDosNumerosDoEsquemaTests
{
    private static readonly string[] Limites = ["maximum", "minimum", "multipleOf", "exclusiveMaximum", "exclusiveMinimum"];

    [Fact(DisplayName = "Definições e propriedades com limites numéricos declaram tipo numérico")]
    public void Esquemas_ComLimitesNumericos_DeclaramTipoNumerico()
    {
        string[] violacoes = [.. ArquivosDoEsquema.SelectMany(arquivo =>
            Violacoes(Esquema(arquivo), arquivo, ResolverReferencia))];

        violacoes.Should().BeEmpty("cada limite numérico precisa de tipo; caminhos: {0}", string.Join(", ", violacoes));
    }

    [Theory]
    [InlineData("coleta.schema.json#/properties/opcoesDosDados/items/properties/quantidadeMinimaDeEscolhas")]
    [InlineData("coleta.schema.json#/properties/opcoesDosDados/items/properties/quantidadeMaximaDeEscolhas")]
    [InlineData("formulario.schema.json#/$defs/grupo/properties/maximo")]
    [InlineData("distribuicao-de-vagas.schema.json#/$defs/modalidade/properties/quantidadeDeclarada")]
    public void NumeroAnulavel_ComValorNulo_Valida(string definicao)
    {
        ArgumentNullException.ThrowIfNull(definicao);
        // O $ref ao inteiro exclui nulo; os quatro máximos diretos são conferidos com as colunas em InteirosDoEsquemaEColunasTests.
        CaminhosComErro(Documento("null"), definicao).Should().BeEmpty();
    }

    [Theory]
    [InlineData("items", false)]
    [InlineData("items", true)]
    [InlineData("allOf", false)]
    [InlineData("allOf", true)]
    [InlineData("oneOf", false)]
    [InlineData("oneOf", true)]
    [InlineData("anyOf", false)]
    [InlineData("anyOf", true)]
    public void Subesquema_ComLimite_ExigeTipoNumerico(string chave, bool tipado)
    {
        JsonNode ramo = Documento(tipado ? """{"maximum":10,"type":"integer"}""" : """{"maximum":10}""");
        JsonNode raiz = new JsonObject { [chave] = chave == "items" ? ramo : new JsonArray(ramo) };
        string[] violacoes = [.. Violacoes(raiz, "memoria", (_, _) => throw new InvalidOperationException())];
        violacoes.Should().HaveCount(tipado ? 0 : 1);
    }

    [Theory]
    [InlineData("oneOf", false)]
    [InlineData("oneOf", true)]
    [InlineData("anyOf", false)]
    [InlineData("anyOf", true)]
    public void RamoComReferencia_ComLimite_ExigeTipoNumerico(string chave, bool tipado)
    {
        JsonNode alvo = Documento(tipado ? """{"type":"number"}""" : """{"type":"string"}""");
        JsonNode raiz = new JsonObject { [chave] = new JsonArray(Documento("""{"maximum":10,"$ref":"#/$defs/alvo"}""")) };
        string[] violacoes = [.. Violacoes(raiz, "memoria", (_, _) => alvo)];
        violacoes.Should().HaveCount(tipado ? 0 : 1);
    }

    [Theory]
    [InlineData("then")]
    [InlineData("else")]
    [InlineData("not")]
    public void RamoCondicional_ComLimite_NaoContaComoDefinicao(string chave)
    {
        JsonNode raiz = new JsonObject { [chave] = Documento("""{"maximum":10,"properties":{"campo":{"maximum":10}}}""") };
        Violacoes(raiz, "memoria", (_, _) => throw new InvalidOperationException()).Should().BeEmpty();
    }

    private static bool TemLimite(JsonNode no) => Limites.Any(chave => no[chave] is not null);

    private static IEnumerable<string> Violacoes(JsonNode raiz, string arquivo, Func<string, string, JsonNode> resolver) =>
        SubesquemasEmTodosOsNiveis(raiz, arquivo).Where(par => par.Independente && TemLimite(par.No)
            && !TemTipoNumerico(par.No, arquivo, [], resolver)).Select(static par => par.Caminho);

    private static bool TemTipoNumerico(JsonNode no, string arquivo, HashSet<string> visitados, Func<string, string, JsonNode> resolver)
    {
        if (no["type"] is JsonValue tipo && tipo.TryGetValue<string>(out string? valor) && valor is "integer" or "number")
            return true;
        if (no["type"] is JsonArray tipos && tipos.Any(t => t?.GetValue<string>() is "integer" or "number"))
            return true;
        if (no["$ref"] is JsonValue referencia && referencia.TryGetValue<string>(out string? alvo)
            && alvo is not null && ReferenciaTemTipoNumerico(arquivo, alvo, visitados, resolver))
            return true;
        return new[] { "allOf", "oneOf" }.Select(chave => no[chave]).OfType<JsonArray>()
            .Any(lista => lista.OfType<JsonObject>().Any(item => TemTipoNumerico(item, arquivo, visitados, resolver)));
    }

    private static bool ReferenciaTemTipoNumerico(string arquivo, string referencia, HashSet<string> visitados, Func<string, string, JsonNode> resolver)
    {
        if (!visitados.Add(arquivo + "#" + referencia))
            return false;
        string destino = referencia.Split('#', 2)[0];
        return TemTipoNumerico(resolver(arquivo, referencia), destino.Length == 0 ? arquivo : destino, visitados, resolver);
    }
}
