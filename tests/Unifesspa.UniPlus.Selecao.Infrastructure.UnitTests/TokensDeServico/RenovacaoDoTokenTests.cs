namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Selecao.Infrastructure.Geo;

/// <summary>Quando o token guardado é reaproveitado, renovado ou descartado.</summary>
public sealed class RenovacaoDoTokenTests
{
    private const int InicioDaMargem = RespostasSimuladas.ValidadeDoTokenEmSegundos - ProvedorDoGeoDeTeste.MargemEmSegundos;

    private readonly FakeTimeProvider _relogio = new(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Obter_AntesDaMargem_ReaproveitaOToken()
    {
        using RedeSimulada rede = new(RespostasSimuladas.TokensNumerados());
        using GeoTokenProvider provedor = ProvedorDoGeoDeTeste.Criar(rede, relogio: _relogio);
        await provedor.ObterAsync(CancellationToken.None);

        _relogio.Advance(TimeSpan.FromSeconds(InicioDaMargem - 1));

        (await provedor.ObterAsync(CancellationToken.None)).Should().Be("token-1");
        rede.Recebidas.Should().ContainSingle();
    }

    [Fact]
    public async Task Obter_NoInicioDaMargem_RenovaAntesDoVencimento()
    {
        using RedeSimulada rede = new(RespostasSimuladas.TokensNumerados());
        using GeoTokenProvider provedor = ProvedorDoGeoDeTeste.Criar(rede, relogio: _relogio);
        await provedor.ObterAsync(CancellationToken.None);

        _relogio.Advance(TimeSpan.FromSeconds(InicioDaMargem));

        (await provedor.ObterAsync(CancellationToken.None)).Should().Be("token-2");
        rede.Recebidas.Should().HaveCount(2);
    }

    [Fact]
    public async Task Obter_PedidosSimultaneos_FazUmaSoRenovacao()
    {
        TaskCompletionSource<HttpResponseMessage> respostaDoKeycloak = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using RedeSimulada rede = new(_ => respostaDoKeycloak.Task);
        using GeoTokenProvider provedor = ProvedorDoGeoDeTeste.Criar(rede, relogio: _relogio);

        Task<string>[] pedidos = [.. Enumerable.Range(0, 10).Select(_ => provedor.ObterAsync(CancellationToken.None))];
        pedidos.Should().OnlyContain(pedido => !pedido.IsCompleted);
        respostaDoKeycloak.SetResult(RespostasSimuladas.Token("token-unico"));

        (await Task.WhenAll(pedidos)).Should().OnlyContain(token => token == "token-unico");
        rede.Recebidas.Should().ContainSingle();
    }

    [Fact]
    public async Task Descartar_TokenJaSubstituido_MantemOAtual()
    {
        using RedeSimulada rede = new(RespostasSimuladas.TokensNumerados());
        using GeoTokenProvider provedor = ProvedorDoGeoDeTeste.Criar(rede, relogio: _relogio);
        string recusado = await provedor.ObterAsync(CancellationToken.None);
        await provedor.DescartarAsync(recusado, CancellationToken.None);
        string atual = await provedor.ObterAsync(CancellationToken.None);

        await provedor.DescartarAsync(recusado, CancellationToken.None);

        (await provedor.ObterAsync(CancellationToken.None)).Should().Be(atual).And.Be("token-2");
        rede.Recebidas.Should().HaveCount(2);
    }

    [Fact]
    public async Task Descartar_CanceladoDuranteUmaRenovacao_EncerraSemEsperarPorEla()
    {
        TaskCompletionSource<HttpResponseMessage> respostaDoKeycloak = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using RedeSimulada rede = new(_ => respostaDoKeycloak.Task);
        using GeoTokenProvider provedor = ProvedorDoGeoDeTeste.Criar(rede, relogio: _relogio);
        using CancellationTokenSource cancelamento = new();
        Task<string> renovacao = provedor.ObterAsync(CancellationToken.None);
        Task descarte = provedor.DescartarAsync("token-recusado", cancelamento.Token);
        descarte.IsCompleted.Should().BeFalse();

        await cancelamento.CancelAsync();
        await FluentActions.Awaiting(() => descarte).Should().ThrowAsync<OperationCanceledException>();
        renovacao.IsCompleted.Should().BeFalse();
        respostaDoKeycloak.SetResult(RespostasSimuladas.Token("token-1"));
        (await renovacao).Should().Be("token-1");
    }

    [Theory]
    [InlineData("consulta-de-endereco", "&scope=consulta-de-endereco")]
    [InlineData(" ", "")]
    [InlineData(null, "")]
    public async Task Obter_EnviaACredencialEOEscopoQuandoHouver(string? escopo, string finalDoCorpo)
    {
        using RedeSimulada rede = new(RespostasSimuladas.TokensNumerados());
        using GeoTokenProvider provedor = ProvedorDoGeoDeTeste.Criar(rede, ProvedorDoGeoDeTeste.CredencialValida(escopo));

        await provedor.ObterAsync(CancellationToken.None);

        rede.Recebidas.Should().ContainSingle().Which.Corpo.Should().Be(
            "grant_type=client_credentials&client_id=cliente-do-geo&client_secret=segredo-do-geo" + finalDoCorpo);
    }

    [Fact]
    public async Task Obter_TokenRenovado_RegistraSemOSegredoNemOToken()
    {
        RegistroDeLog<GeoTokenProvider> registro = new();
        using RedeSimulada rede = new(RespostasSimuladas.TokensNumerados());
        using GeoTokenProvider provedor = ProvedorDoGeoDeTeste.Criar(rede, registro: registro);

        await provedor.ObterAsync(CancellationToken.None);

        registro.Mensagens.Should().Equal(
            (LogLevel.Debug, "Token de acesso ao Geo renovado. ClientId=cliente-do-geo ExpiresInSeconds=300"));
    }
}
