namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Contratos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

public sealed class NumerosDoEsquemaTemMaximoTests
{
    // Números do quadro de pesos e do corte por área do ENEM ainda estão sem máximo declarado.
    private static readonly HashSet<string> SemColuna =
    [
        "pesos-por-area.schema.json#/$defs/areaDePeso/properties/peso",
        "eliminacao.schema.json#/$defs/parametrosNotaMinimaEtapa/properties/notaMinima",
        "eliminacao.schema.json#/$defs/parametrosCorteEmArea/properties/minimo",
    ];

    [Fact]
    public void NumeroComPrecisaoOuInteiro_DeclaraMaximoOuNaoTemColuna()
    {
        string pasta = LeituraDoEsquemaDeTeste.Pasta;
        List<string> semMaximo = [];
        foreach (string arquivo in Directory.GetFiles(pasta, "*.schema.json"))
        {
            JsonNode raiz = JsonNode.Parse(File.ReadAllText(arquivo))!;
            Percorrer(raiz, Path.GetFileName(arquivo) + "#", semMaximo);
        }
        semMaximo.Should().BeEmpty("números com coluna precisam declarar seu máximo; parâmetros de eliminação vivem em JSON");
    }

    private static void Percorrer(JsonNode no, string caminho, List<string> semMaximo)
    {
        if (no is JsonObject objeto)
        {
            PercorrerObjeto(objeto, caminho, semMaximo);
        }
        else if (no is JsonArray lista)
        {
            for (int i = 0; i < lista.Count; i++)
            {
                if (lista[i] is { } filho) Percorrer(filho, caminho + "/" + i, semMaximo);
            }
        }
    }

    private static void PercorrerObjeto(JsonObject objeto, string caminho, List<string> semMaximo)
    {
        if (PrecisaDeMaximo(objeto) && !objeto.ContainsKey("maximum") && !ReferenciaLimite(objeto) && !SemColuna.Contains(caminho))
        {
            semMaximo.Add(caminho);
        }
        foreach ((string nome, JsonNode? filho) in objeto)
        {
            if (filho is not null) Percorrer(filho, caminho + "/" + nome, semMaximo);
        }
    }

    private static bool ReferenciaLimite(JsonObject objeto) => objeto["$ref"]?.GetValue<string>() is
        "comuns.schema.json#/$defs/inteiroDe32Bits" or "comuns.schema.json#/$defs/decimalDeEtapaEPrazo";

    private static bool PrecisaDeMaximo(JsonObject objeto) => objeto.ContainsKey("multipleOf")
        || objeto["type"]?.ToJsonString() == "\"integer\""
        || objeto["type"] is JsonArray tipos && tipos.Any(tipo => tipo?.ToJsonString() == "\"integer\"");
}
