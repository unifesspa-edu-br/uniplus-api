namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Diagnostics.Metrics;

/// <summary>Conta falhas por processo e rotina para permitir sua observação operacional.</summary>
public sealed class MetricasDasFalhasDeLeituraDosPrazos : IDisposable
{
    private readonly Meter _medidor = new("Unifesspa.UniPlus.Selecao");
    private readonly Counter<long> _falhas;

    public MetricasDasFalhasDeLeituraDosPrazos() =>
        _falhas = _medidor.CreateCounter<long>("uniplus.selecao.prazos.falhas_de_leitura", description: "Falhas de leitura dos prazos por processo");

    public Meter Medidor => _medidor;

    public void RegistrarFalha(Guid processo, string rotina) => _falhas.Add(1,
        new KeyValuePair<string, object?>("processo_id", processo.ToString()), new KeyValuePair<string, object?>("rotina", rotina));

    public void Dispose() => _medidor.Dispose();
}
