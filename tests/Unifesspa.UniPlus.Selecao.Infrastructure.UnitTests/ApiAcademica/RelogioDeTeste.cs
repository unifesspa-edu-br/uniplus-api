namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.ApiAcademica;

using System.Collections.Concurrent;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

/// <summary>
/// Relógio controlado que avisa quando uma espera começou, para o teste só avançar o tempo depois de ela existir.
/// </summary>
internal sealed class RelogioDeTeste() : FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero))
{
    private readonly ConcurrentDictionary<TimeSpan, SemaphoreSlim> _iniciadas = new();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ITimer temporizador = base.CreateTimer(callback, state, dueTime, period);
        IniciadasDe(dueTime).Release();
        return temporizador;
    }

    /// <summary>Aguarda começar uma espera desta duração e avança o relógio até o fim dela.</summary>
    public async Task ConcluirEsperaAsync(TimeSpan duracao)
    {
        bool iniciada = await IniciadasDe(duracao).WaitAsync(CenarioDaApiAcademica.LimiteDoTeste);
        iniciada.Should().BeTrue($"uma espera de {duracao} deveria ter começado");
        Advance(duracao);
    }

    private SemaphoreSlim IniciadasDe(TimeSpan duracao) => _iniciadas.GetOrAdd(duracao, static _ => new SemaphoreSlim(0));
}
