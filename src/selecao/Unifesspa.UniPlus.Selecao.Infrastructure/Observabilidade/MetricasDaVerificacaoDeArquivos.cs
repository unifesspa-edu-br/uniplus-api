namespace Unifesspa.UniPlus.Selecao.Infrastructure.Observabilidade;

using System.Diagnostics.Metrics;

using Unifesspa.UniPlus.Application.Abstractions.Monitoramento;

/// <summary>
/// Quantos arquivos das pessoas candidatas esperam verificação e há quanto tempo espera o mais antigo. Cada cópia da
/// API mede o mesmo banco e publica o mesmo valor: quem lê toma o maior, sem somar. Nenhuma medida tem etiqueta.
/// </summary>
public sealed class MetricasDaVerificacaoDeArquivos : IDisposable
{
    public const string NomeDoMedidor = "Unifesspa.UniPlus.Arquivos";

    private const string UnidadeSegundos = "s";
    private const double MilissegundosPorSegundo = 1000.0;

    private readonly Meter _medidor = new(NomeDoMedidor);
    private readonly TimeProvider _relogio;
    private readonly InstanteDaUltimaAmostra _instanteDaUltimaAmostra;
    private long _quantidade;
    private long _idadeDoMaisAntigoEmMs;

    public MetricasDaVerificacaoDeArquivos(TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(relogio);

        _relogio = relogio;
        _instanteDaUltimaAmostra = new InstanteDaUltimaAmostra(relogio);
        CriarGaugesDaEspera();
        _medidor.CreateObservableGauge(
            "uniplus.arquivos.amostra.idade", _instanteDaUltimaAmostra.IdadeEmSegundos, UnidadeSegundos, "Tempo desde a última medição bem-sucedida");
    }

    private void CriarGaugesDaEspera()
    {
        _medidor.CreateObservableGauge(
            "uniplus.arquivos.em_verificacao.quantidade",
            () => Interlocked.Read(ref _quantidade),
            description: "Arquivos de pessoas candidatas que esperam verificação");
        _medidor.CreateObservableGauge(
            "uniplus.arquivos.em_verificacao.idade_mais_antiga",
            () => Interlocked.Read(ref _idadeDoMaisAntigoEmMs) / MilissegundosPorSegundo,
            UnidadeSegundos,
            "Há quanto tempo o envio do arquivo em verificação mais antigo foi confirmado; 0 sem arquivo em verificação");
    }

    /// <summary>O medidor das medidas, para quem precisa escutá-lo.</summary>
    public Meter Medidor => _medidor;

    public void AtualizarAmostra(long quantidade, DateTimeOffset? confirmacaoMaisAntiga)
    {
        DateTimeOffset agora = _relogio.GetUtcNow();
        TimeSpan idade = confirmacaoMaisAntiga is { } desde && agora > desde ? agora - desde : TimeSpan.Zero;

        Interlocked.Exchange(ref _quantidade, quantidade);
        Interlocked.Exchange(ref _idadeDoMaisAntigoEmMs, (long)idade.TotalMilliseconds);
        _instanteDaUltimaAmostra.Registrar(agora);
    }

    public void Dispose() => _medidor.Dispose();
}
