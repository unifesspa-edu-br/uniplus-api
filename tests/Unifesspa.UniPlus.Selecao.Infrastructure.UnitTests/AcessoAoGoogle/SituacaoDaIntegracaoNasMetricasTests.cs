namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using System.Diagnostics.Metrics;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

public sealed class SituacaoDaIntegracaoNasMetricasTests
{
    [Theory]
    [InlineData("false", true, "desligada")]
    [InlineData("true", true, "ligada")]
    [InlineData("true", false, "configuracao_incompleta")]
    public void Metrica_MarcaSoASituacaoAtual(string habilitada, bool completa, string situacao)
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Configuracao["GoogleWorkspace:Enabled"] = habilitada;
        if (!completa)
        {
            cenario.Configuracao.Remove("GoogleWorkspace:OrganizerEmail");
        }

        Dictionary<string, int> series = Ler(cenario.Provedores.GetRequiredService<MetricasDoAcessoAoGoogle>());

        series.Keys.Should().BeEquivalentTo("desligada", "ligada", "configuracao_incompleta");
        series.Where(static serie => serie.Value == 1).Should().ContainSingle().Which.Key.Should().Be(situacao);
    }

    private static Dictionary<string, int> Ler(MetricasDoAcessoAoGoogle metricas)
    {
        Dictionary<string, int> series = new(StringComparer.Ordinal);
        using MeterListener ouvinte = new();
        ouvinte.InstrumentPublished = (instrumento, proprio) =>
        {
            if (ReferenceEquals(instrumento.Meter, metricas.Medidor))
            {
                proprio.EnableMeasurementEvents(instrumento);
            }
        };
        ouvinte.SetMeasurementEventCallback<int>((_, valor, etiquetas, _) => series[(string)etiquetas[0].Value!] = valor);
        ouvinte.Start();
        ouvinte.RecordObservableInstruments();

        return series;
    }
}
