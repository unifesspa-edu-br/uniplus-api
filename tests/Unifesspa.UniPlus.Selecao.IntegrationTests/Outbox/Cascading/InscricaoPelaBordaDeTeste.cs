namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A inscrição da candidata de teste pela borda HTTP: iniciar o rascunho, montar o pedido de envio e enviar.</summary>
internal static class InscricaoPelaBordaDeTeste
{
    internal const string Dono = "sub-comprovante-publicado";

    internal static async Task<JsonElement> IniciarAsync(HttpClient client, Guid processoId)
    {
        using HttpResponseMessage iniciada = await EnviarAsync(client, HttpMethod.Post, $"/api/selecao/processos-seletivos/{processoId}/inscricao", "inscricao", null, null, null);
        JsonElement rascunho = await iniciada.Content.ReadFromJsonAsync<JsonElement>();
        iniciada.StatusCode.Should().Be(HttpStatusCode.OK, rascunho.ToString());

        return rascunho;
    }

    /// <summary>A inscrição da candidata como está agora, com o ETag que o próximo envio precisa trazer.</summary>
    internal static async Task<JsonElement> LerAsync(HttpClient client, Guid processoId)
    {
        using HttpResponseMessage lida = await EnviarAsync(client, HttpMethod.Get, $"/api/selecao/processos-seletivos/{processoId}/inscricao", "inscricao", null, null, null);
        JsonElement rascunho = await lida.Content.ReadFromJsonAsync<JsonElement>();
        lida.StatusCode.Should().Be(HttpStatusCode.OK, rascunho.ToString());

        return rascunho;
    }

    /// <summary>O envio do rascunho com o ETag que ele devolveu ao ser iniciado.</summary>
    internal static Task<HttpResponseMessage> EnviarORascunhoAsync(HttpClient client, Guid processoId, JsonElement rascunho) =>
        EnviarAsync(
            client, HttpMethod.Post, $"/api/selecao/processos-seletivos/{processoId}/inscricao/envio", "recibo-da-inscricao",
            PedidoDeEnvio(rascunho), rascunho.GetProperty("eTag").GetString(), null);

    internal static async Task<HttpResponseMessage> EnviarAsync(
        HttpClient client, HttpMethod metodo, string rota, string recurso, object? corpo, string? ifMatch, string? chave)
    {
        using HttpRequestMessage request = new(metodo, new Uri(rota, UriKind.Relative));
        PrepararRequest(request, recurso);
        AdicionarCorpoEPrecondicoes(request, corpo, ifMatch, metodo, chave);

        return await client.SendAsync(request);
    }

    internal static object PedidoDeEnvio(JsonElement rascunho) => new
    {
        ofertaCursoId = rascunho.GetProperty("escolhasDeCurso").GetProperty("ofertas")[0].GetProperty("ofertaCursoOrigemId").GetGuid(),
        respostas = RespostasDoEnvio(),
        grupos = new { },
        aceites = Array.Empty<object>(),
    };

    internal static Dictionary<string, object?> RespostasDeIdentificacao() => new(StringComparer.Ordinal)
    {
        ["NOME"] = PersonasDeTeste.NomeFernandaDrumond,
        ["DESEJA_NOME_SOCIAL"] = false,
        ["NACIONALIDADE"] = "NATO",
        ["CPF"] = PersonasDeTeste.FernandaDrumond.Valor,
        ["DOCUMENTO_IDENTIFICACAO"] = "RG",
        ["RG_NUMERO"] = "1234567",
        ["RG_ORGAO_EMISSOR"] = "SSP",
        ["RG_UF"] = "PA",
        ["RG_DATA_EMISSAO"] = "2010-01-01",
        ["DATA_NASCIMENTO"] = "2000-01-01",
        ["NATURALIDADE_UF"] = "PA",
        ["NATURALIDADE_MUNICIPIO"] = "1504208",
        ["NOME_MAE"] = "Maria Drumond",
    };

    internal static Dictionary<string, object?> RespostasComplementares() => new(StringComparer.Ordinal)
    {
        ["ESTADO_CIVIL"] = "SOLTEIRO",
        ["SEXO"] = "FEMININO",
        ["SEXO_CIVIL"] = "FEMININO",
        ["IDENTIDADE_GENERO"] = "PREFIRO_NAO_INFORMAR",
        ["ORIENTACAO_SEXUAL"] = "PREFIRO_NAO_INFORMAR",
        ["COR_RACA"] = "NAO_INFORMADO",
        ["EMAIL"] = "fernanda.drumond@example.com",
        ["TELEFONE"] = "94999999999",
        ["TIPO_ENDERECO"] = "URBANO",
        ["ENDERECO_RESIDENCIAL"] = new { cep = "68500000", logradouro = "Rua Exemplo", bairro = "Bairro Modelo", cidade = new { codigoIbge = "1504208", uf = "PA" } },
    };

    internal static Dictionary<string, object?> RespostasDoEnvio()
    {
        Dictionary<string, object?> respostas = RespostasDeIdentificacao();
        foreach ((string codigo, object? valor) in RespostasComplementares())
        {
            respostas.Add(codigo, valor);
        }

        return respostas;
    }

    internal static void PrepararRequest(HttpRequestMessage request, string recurso)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Dono);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, PersonasDeTeste.FernandaDrumond.Valor);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.NameHeader, PersonasDeTeste.NomeFernandaDrumond);
        request.Headers.TryAddWithoutValidation("Accept", $"application/vnd.uniplus.{recurso}.v1+json");
    }

    internal static void AdicionarCorpoEPrecondicoes(HttpRequestMessage request, object? corpo, string? ifMatch, HttpMethod metodo, string? chave)
    {
        if (corpo is not null)
        {
            request.Content = JsonContent.Create(corpo);
        }

        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        if (metodo != HttpMethod.Get)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.CreateVersion7().ToString("N"));
        }
    }
}
