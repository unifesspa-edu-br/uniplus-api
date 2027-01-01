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
    private static readonly TimeSpan TempoLimite = TimeSpan.FromMilliseconds(500);

    private readonly CifraLigadaAoVaultSimulado _cenario = new(tempoLimite: TempoLimite);

    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Fact]
    public async Task VaultInacessivel_RespostaNaoTrazOEndereco() =>
        await RespostaNaoTrazAsync(new Uri(_cenario.Vault.Endereco).Authority);

    [Fact]
    public async Task VaultSelado_RespostaNaoTrazAMensagemDoVault()
    {
        _cenario.Vault.StatusDoLogin = 503;
        _cenario.Vault.Ligar();

        await RespostaNaoTrazAsync(VaultSimulado.MensagemDeRecusa);
    }

    [Fact]
    public async Task VaultSemResposta_RespostaNaoTrazODetalheDoTempoEsgotado()
    {
        _cenario.Vault.Ligar();
        _cenario.Vault.ReterProximaOperacao();

        await RespostaNaoTrazAsync("HttpClient.Timeout");
    }

    private async Task RespostaNaoTrazAsync(string detalheInterno)
    {
        EncryptionFailureException excecao = await FalhaDaCifraAsync();
        excecao.ToString().Should().Contain(detalheInterno, "o detalhe precisa existir para a resposta poder escondê-lo");
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();

        await MiddlewareDeErrosDeTeste.Criar(_ => throw excecao).InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        using JsonDocument corpo = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        corpo.RootElement.GetProperty("code").GetString().Should().Be("uniplus.internal.unexpected");
        corpo.RootElement.GetRawText().Should().NotContain(detalheInterno).And.NotContainEquivalentOf("vault");
    }

    private async Task<EncryptionFailureException> FalhaDaCifraAsync()
    {
        Func<Task> operacao = () => _cenario.OperarAsync(ServicoDoVault.Cifra);

        return (await operacao.Should().ThrowAsync<EncryptionFailureException>()).Which;
    }
}
