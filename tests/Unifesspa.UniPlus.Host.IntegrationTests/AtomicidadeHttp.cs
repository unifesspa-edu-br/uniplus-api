namespace Unifesspa.UniPlus.Host.IntegrationTests;

using System.Net;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

internal static class AtomicidadeHttp
{
    internal static async Task<HttpClient> ClienteAsync(WebApplicationFactory<HostAssemblyMarker> host, string conta, PermissaoConfiguracao permissao)
    {
        HttpClient cliente = host.CreateClient();
        await ConcessaoParaManterCadastro.ConcederAsync(host.Services, conta, permissao);
        cliente.DefaultRequestHeaders.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        cliente.DefaultRequestHeaders.Add(TestAuthHandler.UserIdHeader, conta);
        return cliente;
    }

    internal static async Task<HttpResponseMessage> PostarAsync(HttpClient cliente, string rota, string chave, object? corpo = null)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(rota, UriKind.Relative));
        pedido.Headers.Add("Idempotency-Key", chave);
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        return await cliente.SendAsync(pedido);
    }

    internal static async Task ConferirReplayAsync(Func<Task<HttpResponseMessage>> postar, HttpResponseMessage original, HttpStatusCode situacao)
    {
        using HttpResponseMessage replay = await postar();
        replay.StatusCode.Should().Be(situacao);
        replay.Headers.GetValues("Idempotency-Replayed").Should().ContainSingle().Which.Should().Be("true");
        (await replay.Content.ReadAsByteArrayAsync()).Should().Equal(await original.Content.ReadAsByteArrayAsync());
    }
}

internal sealed class CifraDeTeste : IUniPlusEncryptionService
{
    private int _tentativas;

    public bool FalharUmaVez { get; init; }
    public bool FalharSempre { get; init; }
    public bool Aguardar { get; init; }
    public Func<CancellationToken, Task>? AntesDeFalhar { get; init; }
    public TaskCompletionSource Iniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Liberar { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task<byte[]> EncryptAsync(string keyName, byte[] plaintext, CancellationToken cancellationToken = default)
    {
        if (keyName != IdempotencyOptions.EncryptionKeyName) return plaintext;
        if (FalharSempre || (FalharUmaVez && Interlocked.Increment(ref _tentativas) == 1))
        {
            if (AntesDeFalhar is not null) await AntesDeFalhar(cancellationToken);
            throw new EncryptionFailureException();
        }
        if (Aguardar)
        {
            Iniciada.TrySetResult();
            await Liberar.Task.WaitAsync(cancellationToken);
        }
        return plaintext;
    }

    public Task<byte[]> DecryptAsync(string keyName, byte[] ciphertext, CancellationToken cancellationToken = default) => Task.FromResult(ciphertext);
}
