namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Cryptography;

using System.Collections.Concurrent;
using System.Text.Json;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

/// <summary>
/// Servidor HTTP local que responde como o Transit engine às operações sobre uma chave e guarda os pedidos recebidos. O
/// comportamento do Vault de verdade é conferido nos testes de integração.
/// </summary>
internal sealed class TransitDeTeste : IAsyncDisposable
{
    private readonly WebApplication _servidor;

    private TransitDeTeste(WebApplication servidor) => _servidor = servidor;

    public ConcurrentQueue<(string Operacao, JsonElement Corpo)> Pedidos { get; } = new();

    /// <param name="responder">Recebe a operação, como <c>encrypt</c>, e devolve a resposta.</param>
    public static async Task<TransitDeTeste> IniciarAsync(Func<string, IResult> responder)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        TransitDeTeste transit = new(builder.Build());
        transit._servidor.Map("/v1/transit/{operacao}/{**chave}", async (string operacao, Stream corpo) =>
        {
            transit.Pedidos.Enqueue((operacao, await JsonSerializer.DeserializeAsync<JsonElement>(corpo)));
            return responder(operacao);
        });
        await transit._servidor.StartAsync();
        return transit;
    }

    public static IResult Dados(object dados) => Results.Json(new { data = dados });

    public static IResult Recusa(int estado, string mensagem) => Results.Json(new { errors = new[] { mensagem } }, statusCode: estado);

    public ConsultaDasChavesNoVault CriarConsulta() => CriarConsulta(_servidor.Urls.Single());

    public static ConsultaDasChavesNoVault CriarConsulta(string endereco)
    {
        EncryptionOptions opcoes = new() { Provider = "vault", VaultAddress = endereco, VaultToken = "token-de-teste" };
        opcoes.BlindIndexKeyVersions["chave-na-versao-3"] = 3;
        // Folgado: no runner carregado, a primeira chamada ao servidor local passa do limite da verificação.
        return new ConsultaDasChavesNoVault(Options.Create(opcoes), TimeSpan.FromSeconds(30));
    }

    public ValueTask DisposeAsync() => _servidor.DisposeAsync();
}
