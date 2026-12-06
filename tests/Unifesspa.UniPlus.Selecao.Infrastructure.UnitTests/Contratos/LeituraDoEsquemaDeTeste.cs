namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Contratos;

using System.Text.Json.Nodes;

internal static class LeituraDoEsquemaDeTeste
{
    internal static string Pasta => Path.Join(AppContext.BaseDirectory, "Contratos", "selecao-configuracao", "v1");

    internal static JsonNode LerCampo(string arquivo, string caminho)
    {
        JsonNode raiz = JsonNode.Parse(File.ReadAllText(Path.Join(Pasta, arquivo)))!;
        return caminho.Split('/', StringSplitOptions.RemoveEmptyEntries).Aggregate(raiz, static (no, chave) => no[chave]!);
    }
}
