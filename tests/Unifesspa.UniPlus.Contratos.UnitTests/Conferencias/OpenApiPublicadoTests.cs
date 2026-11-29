namespace Unifesspa.UniPlus.Contratos.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Contratos.UnitTests.Hosting;
using Unifesspa.UniPlus.Contratos.UnitTests.TestSupport;
using Unifesspa.UniPlus.TestSupport;

public sealed class OpenApiPublicadoTests
{
    private static readonly JsonSerializerOptions Opcoes = new() { WriteIndented = true };

    [Fact]
    public async Task OpenApi_PosicaoNosDiagnosticos_OpcionalSemNuloEComIndicesPositivos()
    {
        HttpClient cliente = HostsDoProdutoIniciados.Obter(HostsDoProdutoIniciados.UniPlus).Cliente;
        using JsonDocument documento = JsonDocument.Parse(await cliente.GetStringAsync(new Uri("/openapi/selecao.json", UriKind.Relative)));
        JsonElement schemas = documento.RootElement.GetProperty("components").GetProperty("schemas");
        JsonElement item = schemas.GetProperty("ItemDeErroDeCampo");
        item.GetProperty("required").EnumerateArray().Select(x => x.GetString()).Should().NotContain("posicaoNoArquivo");
        item.GetProperty("properties").GetProperty("posicaoNoArquivo").GetProperty("$ref").GetString()
            .Should().Be("#/components/schemas/PosicaoNoArquivoNoFio");
        ConferirIndices(schemas.GetProperty("PosicaoNoArquivoNoFio"));
    }

    private static void ConferirIndices(JsonElement posicao)
    {
        posicao.GetProperty("required").EnumerateArray().Select(x => x.GetString()).Should().Contain("linha").And.NotContain("coluna");
        foreach (string nome in new[] { "linha", "coluna" })
        {
            JsonElement indice = posicao.GetProperty("properties").GetProperty(nome);
            indice.GetProperty("type").GetString().Should().Be("integer");
            indice.GetProperty("minimum").GetInt32().Should().Be(1);
        }
    }

    [Fact(DisplayName = "Os documentos OpenAPI publicados coincidem com as referências")]
    public async Task OpenApi_DocumentosPublicados_CoincidemComReferencias()
    {
        List<string> divergencias = [];
        foreach (string caminho in OpenApiBaselines.Paths())
        {
            string? divergencia = await ConferirAsync(caminho);
            if (divergencia is not null)
            {
                divergencias.Add(divergencia);
            }
        }
        divergencias.Should().BeEmpty(string.Join('\n', divergencias));
    }

    private static async Task<string?> ConferirAsync(string caminho)
    {
        string nome = Path.GetFileName(caminho);
        string executavel = nome == "openapi.portal.json" ? HostsDoProdutoIniciados.Portal : HostsDoProdutoIniciados.UniPlus;
        HttpClient cliente = HostsDoProdutoIniciados.Obter(executavel).Cliente;
        string publicado = await cliente.GetStringAsync(new Uri($"/openapi/{nome[8..]}", UriKind.Relative));
        string obtido = Normalizar(publicado);
        if (obtido == Normalizar(await File.ReadAllTextAsync(caminho)))
        {
            return null;
        }
        string resultado = ResultadoDeConferencia.Gravar(nome, obtido + "\n");
        return ResultadoDeConferencia.Mensagem(resultado, $"contracts/{nome}");
    }

    private static string Normalizar(string json)
    {
        using JsonDocument documento = JsonDocument.Parse(json);
        return JsonSerializer.Serialize(documento.RootElement, Opcoes);
    }
}
