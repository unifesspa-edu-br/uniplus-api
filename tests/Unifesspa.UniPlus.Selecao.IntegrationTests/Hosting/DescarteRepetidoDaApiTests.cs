namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Hosting;

using AwesomeAssertions;
using AwesomeAssertions.Execution;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Wolverine.Runtime;

[Collection(CascadingCollection.Name)]
public sealed class DescarteRepetidoDaApiTests(CascadingFixture fixture)
{
    private const int Repeticoes = 20;

    [Fact(DisplayName = "Descartar várias APIs de teste seguidas encerra cada fila uma única vez e sem erro")]
    public async Task Descartar_VariasApis_EncerraCadaFilaUmaVez()
    {
        List<Descarte> descartes = [];
        for (int i = 0; i < Repeticoes; i++)
        {
            descartes.Add(await IniciarEDescartarAsync());
        }

        // Confere só no fim, para alcançar também a parada atrasada das primeiras APIs.
        using AssertionScope todas = new();
        descartes.Sum(static d => d.Erros).Should().Be(0, "nenhuma fila pode falhar ao encerrar");
        descartes.Sum(static d => d.Repetidas).Should().Be(0, "nenhuma fila pode encerrar mais de uma vez");
        descartes.Sum(static d => d.SemFim).Should().Be(0, "toda fila ativa precisa encerrar");
    }

    private async Task<Descarte> IniciarEDescartarAsync()
    {
        LogsCapturados logs = new();
        await using WebApplicationFactory<HostAssemblyMarker> fabrica = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(logs)))));
        IWolverineRuntime wolverine = fabrica.Services.GetRequiredService<IWolverineRuntime>();
        return new Descarte([.. wolverine.Endpoints.ActiveListeners().Select(static f => f.Uri)], logs);
    }

    private sealed record Descarte(Uri[] Filas, LogsCapturados Logs)
    {
        public int Erros => Logs.Mensagens.Count(static m =>
            m.StartsWith("Unable to stop and drain the listener", StringComparison.Ordinal)
            || m.StartsWith("Failed to 'drain'", StringComparison.Ordinal));

        public int Repetidas => Filas.Count(fila => FinsDe(fila) > 1);

        public int SemFim => Filas.Count(fila => FinsDe(fila) == 0);

        private int FinsDe(Uri fila) => Logs.Mensagens.Count(m => m == $"Stopped message listener at {fila}");
    }
}
