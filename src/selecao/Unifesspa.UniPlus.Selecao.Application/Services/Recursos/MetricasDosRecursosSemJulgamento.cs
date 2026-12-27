namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using System.Diagnostics.Metrics;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Quantos recursos a última procura achou sem julgamento e há quanto tempo o mais antigo esperava, para a operação ver recurso
/// parado. O que se procurou é guardado com <see cref="Interlocked"/> e lido na coleta. A idade da procura torna visível a rotina
/// que parou: ela cresce desde a subida até a primeira e entre elas.
/// </summary>
public sealed class MetricasDosRecursosSemJulgamento : IDisposable
{
    public const string NomeDoMedidor = "Unifesspa.UniPlus.Selecao";

    private const string UnidadeSegundos = "s";
    private const double MilissegundosPorSegundo = 1000.0;

    private readonly Meter _medidor = new(NomeDoMedidor);
    private readonly TimeProvider _relogio;
    private long _quantidade;
    private long _idadeDoMaisAntigoEmMs;
    private long _ultimaAmostraEmTicks;

    public MetricasDosRecursosSemJulgamento(TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(relogio);

        _relogio = relogio;
        _ultimaAmostraEmTicks = relogio.GetUtcNow().UtcTicks;
        CriarGauges();
    }

    /// <summary>O medidor das métricas, para quem precisa escutá-lo.</summary>
    public Meter Medidor => _medidor;

    /// <param name="semJulgamento">O que a procura achou, do mais antigo ao mais novo.</param>
    public void AtualizarAmostra(IReadOnlyList<RecursoSemJulgamento> semJulgamento)
    {
        ArgumentNullException.ThrowIfNull(semJulgamento);

        DateTimeOffset agora = _relogio.GetUtcNow();
        TimeSpan idade = semJulgamento is [RecursoSemJulgamento maisAntigo, ..] ? agora - maisAntigo.RecebidoEm : TimeSpan.Zero;
        Interlocked.Exchange(ref _quantidade, semJulgamento.Count);
        Interlocked.Exchange(ref _idadeDoMaisAntigoEmMs, (long)idade.TotalMilliseconds);
        Interlocked.Exchange(ref _ultimaAmostraEmTicks, agora.UtcTicks);
    }

    public void Dispose() => _medidor.Dispose();

    private void CriarGauges()
    {
        _medidor.CreateObservableGauge(
            "uniplus.selecao.recursos_sem_julgamento",
            () => Interlocked.Read(ref _quantidade),
            description: "Recursos sem julgamento na última procura, limitados ao máximo de cada execução");
        _medidor.CreateObservableGauge(
            "uniplus.selecao.recursos_sem_julgamento.idade_mais_antigo",
            () => Interlocked.Read(ref _idadeDoMaisAntigoEmMs) / MilissegundosPorSegundo,
            UnidadeSegundos,
            "Há quanto tempo o recurso sem julgamento mais antigo esperava na última procura; 0 sem nenhum");
        _medidor.CreateObservableGauge(
            "uniplus.selecao.recursos_sem_julgamento.amostra.idade",
            ObservarIdadeDaAmostra,
            UnidadeSegundos,
            "Tempo desde a última procura bem-sucedida");
    }

    private double ObservarIdadeDaAmostra() =>
        Math.Max(0, (_relogio.GetUtcNow() - new DateTimeOffset(Interlocked.Read(ref _ultimaAmostraEmTicks), TimeSpan.Zero)).TotalSeconds);
}
