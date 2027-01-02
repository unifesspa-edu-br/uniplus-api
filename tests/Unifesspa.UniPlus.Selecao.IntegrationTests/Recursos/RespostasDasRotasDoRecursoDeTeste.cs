namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

/// <summary>O que cada consulta do recurso devolve à pessoa candidata, para comparar dois momentos do julgamento.</summary>
internal static class RespostasDasRotasDoRecursoDeTeste
{
    /// <summary>
    /// Status e corpo de cada rota, todas com sucesso e com conteúdo. O ETag é cabeçalho e não muda porque a versão do recurso não
    /// muda; a hora da leitura é a do relógio do cenário, parado, então também não muda.
    /// </summary>
    /// <param name="consultar">Faz a consulta da rota com o tipo de conteúdo informado, em nome de quem recorreu.</param>
    internal static async Task<Dictionary<string, string>> LerAsync(
        Func<string, string, Task<HttpResponseMessage>> consultar, string recursos, Guid prazoId, Guid arquivo) => new(StringComparer.Ordinal)
        {
            ["lista"] = await CapturarAsync(consultar(recursos, "recursos-da-inscricao")),
            ["formulario"] = await CapturarAsync(consultar($"{recursos}/{prazoId}/formulario", "formulario-do-recurso")),
            ["recurso"] = await CapturarAsync(consultar($"{recursos}/{prazoId}", "recurso")),
            ["versoes"] = await CapturarAsync(consultar($"{recursos}/{prazoId}/versoes", "versoes-do-recurso")),
            ["comprovante"] = await CapturarAsync(consultar($"{recursos}/{prazoId}/versoes/1", "comprovante-do-recurso")),
            ["documento"] = await CapturarAcessoAsync(
                consultar($"{recursos}/{prazoId}/documentos/arquivos/{arquivo}/acesso", "acesso-arquivo-do-candidato")),
        };

    private static async Task<string> CapturarAsync(Task<HttpResponseMessage> envio)
    {
        using HttpResponseMessage resposta = await envio;
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        JsonElement raiz = documento.RootElement;
        int itens = raiz.ValueKind == JsonValueKind.Array ? raiz.GetArrayLength() : raiz.EnumerateObject().Count();
        itens.Should().BePositive(corpo);
        return $"{(int)resposta.StatusCode}|{corpo}";
    }

    // A URL pré-assinada muda com o relógio do armazenamento; o caminho do arquivo e a validade não.
    private static async Task<string> CapturarAcessoAsync(Task<HttpResponseMessage> envio)
    {
        using HttpResponseMessage resposta = await envio;
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument acesso = JsonDocument.Parse(corpo);
        return $"{(int)resposta.StatusCode}|{new Uri(acesso.RootElement.GetProperty("url").GetString()!).AbsolutePath}|"
            + $"{acesso.RootElement.GetProperty("expiraEm").GetDateTimeOffset():O}";
    }
}
