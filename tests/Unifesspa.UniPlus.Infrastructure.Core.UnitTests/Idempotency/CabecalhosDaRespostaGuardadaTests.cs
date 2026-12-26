namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Idempotency;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;

using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

public sealed class CabecalhosDaRespostaGuardadaTests
{
    private const string SemGuardar = "no-store,no-cache";

    [Fact]
    public void Repetir_RespostaComCacheControl_DevolveOMesmoValor()
    {
        DefaultHttpContext original = new();
        original.Response.Headers.CacheControl = SemGuardar;

        IHeaderDictionary repetidos = Repetir(StoredResponse.SerializeHeaders(original.Response));

        repetidos.CacheControl.ToString().Should().Be(SemGuardar);
    }

    [Fact]
    public void Guardar_RespostaSemCacheControl_NaoCriaValor()
    {
        DefaultHttpContext original = new();
        original.Response.ContentType = "application/json";

        string guardados = StoredResponse.SerializeHeaders(original.Response);

        JsonSerializer.Deserialize<Dictionary<string, string>>(guardados)!.Keys.Should().Equal("Content-Type");
        Repetir(guardados).CacheControl.Should().BeEmpty();
    }

    // A forma em que ficaram as respostas guardadas antes de o Cache-Control entrar na lista.
    [Fact]
    public void Repetir_RespostaGuardadaSemCacheControl_DevolveOQueTinha()
    {
        IHeaderDictionary repetidos = Repetir("""{"Content-Type":"application/json","Location":"/recurso/1","ETag":"\"abc\""}""");

        repetidos.Location.ToString().Should().Be("/recurso/1");
        repetidos.ETag.ToString().Should().Be("\"abc\"");
        repetidos.CacheControl.Should().BeEmpty();
    }

    private static IHeaderDictionary Repetir(string cabecalhosGuardados)
    {
        DefaultHttpContext http = new();
        ResourceExecutingContext contexto = ApoioDaExecucaoIdempotente.CriarContexto(http);
        IdempotencyEntry guardada = new() { ResponseStatus = StatusCodes.Status201Created, ResponseHeadersJson = cabecalhosGuardados };

        StoredResponse.Replay(contexto, guardada, [1]);

        return http.Response.Headers;
    }
}
