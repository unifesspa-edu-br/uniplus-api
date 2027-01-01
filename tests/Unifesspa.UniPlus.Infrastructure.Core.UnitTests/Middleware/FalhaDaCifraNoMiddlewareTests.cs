namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Middleware;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Cryptography;

/// <summary>A falha da cifra chega a quem chamou como erro interno, sem nada do Vault na resposta.</summary>
public sealed class FalhaDaCifraNoMiddlewareTests : IAsyncDisposable
{
    // Limite padrão, folgado: a resposta ou a recusa de conexão precisa chegar antes dele, mesmo em máquina carregada.
    private readonly CifraLigadaAoVaultSimulado _cenario = new();

    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Fact]
    public async Task VaultInacessivel_RespostaNaoTrazOEndereco() =>
        await RespostaNaoTrazAsync(_cenario, new Uri(_cenario.Vault.Endereco).Authority);

    [Fact]
    public async Task VaultSelado_RespostaNaoTrazAMensagemDoVault()
    {
        _cenario.Vault.StatusDoLogin = 503;
        _cenario.Vault.Ligar();

        await RespostaNaoTrazAsync(_cenario, VaultSimulado.MensagemDeRecusa);
    }

    [Fact]
    public async Task VaultSemResposta_RespostaNaoTrazODetalheDoTempoEsgotado()
    {
        // Limite curto só aqui: é o tempo esgotado que se prova.
        await using CifraLigadaAoVaultSimulado cenario = new(tempoLimite: TimeSpan.FromMilliseconds(500));
        cenario.Vault.Ligar();
        cenario.Vault.ReterProximaOperacao();

        await RespostaNaoTrazAsync(cenario, "HttpClient.Timeout");
    }

    private static async Task RespostaNaoTrazAsync(CifraLigadaAoVaultSimulado cenario, string detalheInterno)
    {
        EncryptionFailureException excecao = await FalhaDaCifraAsync(cenario);
        excecao.ToString().Should().Contain(detalheInterno, "o detalhe precisa existir para a resposta poder escondê-lo");
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();

        await MiddlewareDeErrosDeTeste.Criar(_ => throw excecao).InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        using JsonDocument corpo = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        corpo.RootElement.GetProperty("code").GetString().Should().Be("uniplus.internal.unexpected");
        corpo.RootElement.GetRawText().Should().NotContain(detalheInterno).And.NotContainEquivalentOf("vault");
    }

    private static async Task<EncryptionFailureException> FalhaDaCifraAsync(CifraLigadaAoVaultSimulado cenario)
    {
        Func<Task> operacao = () => cenario.OperarAsync(ServicoDoVault.Cifra);

        return (await operacao.Should().ThrowAsync<EncryptionFailureException>()).Which;
    }
}
