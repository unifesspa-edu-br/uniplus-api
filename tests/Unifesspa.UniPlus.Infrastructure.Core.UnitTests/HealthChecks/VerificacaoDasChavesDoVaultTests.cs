namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.HealthChecks;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.HealthChecks;

public sealed class VerificacaoDasChavesDoVaultTests
{
    private static readonly ChaveDoVault Chave = new("chave-de-teste", UsoDaChaveDoVault.CifrarEDecifrar);

    private readonly FakeTimeProvider _relogio = new();
    private int _consultas;

    [Fact]
    public async Task ObterFalhasAsync_VinteConsultasSimultaneas_FazemUmaSoExecucao()
    {
        TaskCompletionSource<string?> resposta = CriarResposta();
        VerificacaoDasChavesDoVault verificacao = Criar(_ => resposta.Task);

        Task<IReadOnlyDictionary<ChaveDoVault, string>>[] consultas =
            [.. Enumerable.Range(0, 20).AsParallel().WithDegreeOfParallelism(20).Select(_ => verificacao.ObterFalhasAsync(default))];
        resposta.SetResult(null);
        IReadOnlyDictionary<ChaveDoVault, string>[] resultados = await Task.WhenAll(consultas);

        resultados.Should().HaveCount(20).And.OnlyContain(static falhas => falhas.Count == 0);
        _consultas.Should().Be(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("não encontrada")]
    public async Task ObterFalhasAsync_AntesDeSessentaSegundos_ReaproveitaOResultado(string? motivo)
    {
        VerificacaoDasChavesDoVault verificacao = Criar(_ => Task.FromResult<string?>(motivo));

        await verificacao.ObterFalhasAsync(default);
        _relogio.Advance(TimeSpan.FromSeconds(60) - TimeSpan.FromTicks(1));
        await verificacao.ObterFalhasAsync(default);

        _consultas.Should().Be(1);
    }

    [Fact]
    public async Task ObterFalhasAsync_AosSessentaSegundos_ConsultaDeNovoETrazOResultadoNovo()
    {
        string? motivo = "não encontrada";
        VerificacaoDasChavesDoVault verificacao = Criar(_ => Task.FromResult<string?>(motivo));

        (await verificacao.ObterFalhasAsync(default)).Should().ContainKey(Chave);
        motivo = null;
        _relogio.Advance(TimeSpan.FromSeconds(60));

        (await verificacao.ObterFalhasAsync(default)).Should().BeEmpty();
        _consultas.Should().Be(2);
    }

    [Fact]
    public async Task ObterFalhasAsync_CancelarUmaEspera_NaoInterrompeAOutra()
    {
        TaskCompletionSource<string?> resposta = CriarResposta();
        VerificacaoDasChavesDoVault verificacao = Criar(_ => resposta.Task);
        using CancellationTokenSource cancelamento = new();

        Task<IReadOnlyDictionary<ChaveDoVault, string>> cancelada = verificacao.ObterFalhasAsync(cancelamento.Token);
        Task<IReadOnlyDictionary<ChaveDoVault, string>> mantida = verificacao.ObterFalhasAsync(default);
        await cancelamento.CancelAsync();
        resposta.SetResult(null);

        await FluentActions.Awaiting(() => cancelada).Should().ThrowAsync<OperationCanceledException>();
        (await mantida).Should().BeEmpty();
        _consultas.Should().Be(1);
    }

    [Fact]
    public async Task ObterFalhasAsync_ChaveQueNaoRespondeNoPrazo_FalhaSemAtingirAsOutras()
    {
        ChaveDoVault semResposta = new("chave-sem-resposta", UsoDaChaveDoVault.CalcularHmac);
        VerificacaoDasChavesDoVault verificacao = Criar(
            chave => chave == semResposta ? CriarResposta().Task : Task.FromResult<string?>(null), Chave, semResposta);

        Task<IReadOnlyDictionary<ChaveDoVault, string>> consulta = verificacao.ObterFalhasAsync(default);
        _relogio.Advance(TimeSpan.FromSeconds(2));

        (await consulta).Should().Equal(new Dictionary<ChaveDoVault, string> { [semResposta] = "sem resposta no prazo" });
    }

    [Fact]
    public async Task ObterFalhasAsync_ExecucaoInterrompidaPorErro_NaoEReaproveitada()
    {
        VerificacaoDasChavesDoVault verificacao = Criar(
            _ => _consultas == 1 ? Task.FromException<string?>(new FormatException()) : Task.FromResult<string?>(null));

        await FluentActions.Awaiting(() => verificacao.ObterFalhasAsync(default)).Should().ThrowAsync<FormatException>();

        (await verificacao.ObterFalhasAsync(default)).Should().BeEmpty();
    }

    private VerificacaoDasChavesDoVault Criar(Func<ChaveDoVault, Task<string?>> consultar, params ChaveDoVault[] chaves) =>
        new(chaves.Length == 0 ? [Chave] : chaves, chave =>
        {
            Interlocked.Increment(ref _consultas);
            return consultar(chave);
        }, _relogio);

    private static TaskCompletionSource<string?> CriarResposta() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
