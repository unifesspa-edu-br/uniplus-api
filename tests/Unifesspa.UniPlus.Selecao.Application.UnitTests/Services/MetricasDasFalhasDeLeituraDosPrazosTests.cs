namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Diagnostics.Metrics;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services;

public sealed class MetricasDasFalhasDeLeituraDosPrazosTests
{
    [Fact]
    public void RegistrarFalha_ProcessosERotinas_DistingueDimensoesEIncrementos()
    {
        using MetricasDasFalhasDeLeituraDosPrazos metricas = new();
        using MeterListener listener = new();
        List<(string Nome, long Valor, KeyValuePair<string, object?>[] Marcas)> medidas = [];
        listener.InstrumentPublished = (instrumento, leitor) => { if (instrumento.Meter == metricas.Medidor) leitor.EnableMeasurementEvents(instrumento); };
        listener.SetMeasurementEventCallback<long>((instrumento, valor, marcas, _) => medidas.Add((instrumento.Name, valor, marcas.ToArray())));
        listener.Start();
        Guid primeiro = Guid.NewGuid();
        Guid segundo = Guid.NewGuid();
        metricas.RegistrarFalha(primeiro, "formularios");
        metricas.RegistrarFalha(primeiro, "formularios");
        metricas.RegistrarFalha(segundo, "formularios");
        metricas.RegistrarFalha(primeiro, "convocacoes");
        Conferir(medidas, primeiro, segundo);
    }

    private static void Conferir(List<(string Nome, long Valor, KeyValuePair<string, object?>[] Marcas)> medidas, Guid primeiro, Guid segundo)
    {
        medidas.Should().HaveCount(4);
        medidas.Should().OnlyContain(m => m.Nome == "uniplus.selecao.prazos.falhas_de_leitura" && m.Valor == 1);
        foreach ((string _, long _, KeyValuePair<string, object?>[] marcas) in medidas)
            marcas.Select(m => m.Key).Should().BeEquivalentTo(["processo_id", "rotina"]);
        var grupos = medidas.GroupBy(m => (Processo: m.Marcas.Single(t => t.Key == "processo_id").Value, Rotina: m.Marcas.Single(t => t.Key == "rotina").Value))
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Valor));
        grupos.Should().HaveCount(3);
        grupos[(primeiro.ToString(), "formularios")].Should().Be(2);
        grupos[(segundo.ToString(), "formularios")].Should().Be(1);
        grupos[(primeiro.ToString(), "convocacoes")].Should().Be(1);
    }
}
