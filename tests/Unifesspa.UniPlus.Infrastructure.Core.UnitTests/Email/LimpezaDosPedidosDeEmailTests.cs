namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Email;

public sealed class LimpezaDosPedidosDeEmailTests : IDisposable
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
    private readonly FakeTimeProvider _relogio = new(Agora);
    private readonly IRepositorioDosPedidosDeEmail _repositorio = Substitute.For<IRepositorioDosPedidosDeEmail>();
    private readonly MetricasDaFilaDeEmail _metricas;
    private readonly EmailEntregaOptions _opcoes = new();

    public LimpezaDosPedidosDeEmailTests() => _metricas = new(_relogio);

    public void Dispose() => _metricas.Dispose();

    [Fact]
    public async Task ExecutarAsync_PrazosPadrao_ConsultaCadaRegraComLimiteExato()
    {
        await Criar().ExecutarAsync(default);
        await _repositorio.Received(1).MarcarReservasVencidasComoIncertoAsync(Agora, default);
        await _repositorio.Received(1).ExpirarPendentesAsync(Agora.AddHours(-2), Agora, default);
        await _repositorio.Received(1).LimparFalhosAsync(Agora.AddDays(-7), Agora, default);
        await _repositorio.Received(1).LimparIncertoAsync(Agora.AddHours(-72), Agora, default);
        await _repositorio.Received(1).ExcluirAceitosAsync(Agora.AddDays(-30), Agora, default);
    }

    [Fact]
    public async Task ExecutarAsync_ReservasVencidas_MarcaIncertoAntesDeExpirarPendentes()
    {
        await Criar().ExecutarAsync(default);
        Received.InOrder(() =>
        {
            _ = _repositorio.MarcarReservasVencidasComoIncertoAsync(Agora, default);
            _ = _repositorio.ExpirarPendentesAsync(Agora.AddHours(-2), Agora, default);
        });
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ExecutarAsync_AntesNoEDepoisDoPrazo_InformaOsLimitesAoRepositorio(int segundos)
    {
        DateTimeOffset agora = Agora.AddSeconds(segundos);
        FakeTimeProvider relogio = new(agora);
        await Criar(relogio).ExecutarAsync(default);
        await _repositorio.Received(1).ExpirarPendentesAsync(Agora.AddHours(-2).AddSeconds(segundos), agora, default);
        await _repositorio.Received(1).LimparFalhosAsync(Agora.AddDays(-7).AddSeconds(segundos), agora, default);
        await _repositorio.Received(1).LimparIncertoAsync(Agora.AddDays(-3).AddSeconds(segundos), agora, default);
        await _repositorio.Received(1).ExcluirAceitosAsync(Agora.AddDays(-30).AddSeconds(segundos), agora, default);
    }

    [Fact]
    public async Task ExecutarAsync_FalhaEmUmaRegra_ExecutaAsDemais()
    {
        _repositorio.ExpirarPendentesAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), default)
            .Returns<Task<int>>(_ => throw new TimeoutException("conteúdo privado"));
        await Criar().ExecutarAsync(default);
        await _repositorio.Received(1).LimparFalhosAsync(Agora.AddDays(-7), Agora, default);
        await _repositorio.Received(1).LimparIncertoAsync(Agora.AddHours(-72), Agora, default);
        await _repositorio.Received(1).ExcluirAceitosAsync(Agora.AddDays(-30), Agora, default);
    }

    [Fact]
    public async Task ExecutarAsync_FalhaInesperada_Propaga()
    {
        _repositorio.ExpirarPendentesAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), default)
            .Returns<Task<int>>(_ => throw new InvalidOperationException("defeito"));
        Func<Task> acao = () => Criar().ExecutarAsync(default);
        await acao.Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_IntervaloNaoPositivo_Recusa(int segundos)
    {
        _opcoes.IntervaloDaLimpeza = TimeSpan.FromSeconds(segundos);
        new EmailEntregaOptionsValidator().Validate(null, _opcoes).Failures.Should().ContainSingle()
            .Which.Should().Contain(nameof(EmailEntregaOptions.IntervaloDaLimpeza));
    }

    [Fact]
    public void IntervaloDaLimpeza_ValorPadrao_DezMinutos() =>
        _opcoes.IntervaloDaLimpeza.Should().Be(TimeSpan.FromMinutes(10));

    private LimpezaDosPedidosDeEmail Criar(TimeProvider? relogio = null) => new(_repositorio, Options.Create(_opcoes), relogio ?? _relogio,
        _metricas, NullLogger<LimpezaDosPedidosDeEmail>.Instance, Substitute.For<IServiceScopeFactory>());
}
