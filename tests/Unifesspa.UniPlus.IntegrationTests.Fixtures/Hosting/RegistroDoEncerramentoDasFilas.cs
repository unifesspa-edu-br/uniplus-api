namespace Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using System.Globalization;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Wolverine.Logging;
using Wolverine.Runtime;
using Wolverine.Transports;

/// <summary>
/// Grava em arquivo as filas que cada API de teste começa a encerrar e as que terminou de encerrar. Quando o encerramento de uma
/// API não conclui, a fila que aparece em <see cref="Encerrando"/> e não em <see cref="Parou"/> é a que ficou presa.
/// </summary>
/// <remarks>
/// O arquivo fica ao lado do executável dos testes, um por processo, com uma linha por evento: instante, API, evento e endereço
/// da fila, separados por tabulação. A linha é gravada na hora, para existir mesmo que o processo seja encerrado à força.
/// </remarks>
public sealed class RegistroDoEncerramentoDasFilas : IObserver<IWolverineEvent>
{
    public const string Encerrando = "encerrando";
    public const string Parou = "parou";
    public const string Encerrada = "encerrada";

    private static readonly Lock Gravacao = new();

    private readonly Guid _api;

    private RegistroDoEncerramentoDasFilas(Guid api) => _api = api;

    public static string Arquivo { get; } = Path.Join(
        AppContext.BaseDirectory, string.Create(CultureInfo.InvariantCulture, $"filas-da-api-{Environment.ProcessId}.log"));

    /// <summary>Linhas gravadas até agora por este processo.</summary>
    public static string[] Ler()
    {
        lock (Gravacao)
        {
            return File.Exists(Arquivo) ? File.ReadAllLines(Arquivo) : [];
        }
    }

    /// <summary>Acompanha a API já iniciada. Sem o Wolverine em execução não há fila a acompanhar.</summary>
    internal static void Acompanhar(IHost host)
    {
        if (host.Services.GetServices<IHostedService>().OfType<WolverineRuntime>().SingleOrDefault() is not { } wolverine)
        {
            return;
        }

        RegistroDoEncerramentoDasFilas registro = new(wolverine.Options.UniqueNodeId);
        IHostApplicationLifetime ciclo = host.Services.GetRequiredService<IHostApplicationLifetime>();
        ciclo.ApplicationStopping.Register(() => registro.AcompanharEncerramento(wolverine));
        ciclo.ApplicationStopped.Register(() => registro.Gravar(Encerrada));
    }

    public void OnNext(IWolverineEvent value)
    {
        if (value is ListenerState { Status: ListeningStatus.Stopped } fila)
        {
            Gravar(Parou, fila.Uri);
        }
    }

    public void OnError(Exception error)
    {
        // O Wolverine não encerra a observação com erro.
    }

    public void OnCompleted()
    {
        // O fim da API é registrado por ApplicationStopped.
    }

    // Observa só daqui em diante: uma fila também avisa que parou quando é pausada durante o uso.
    private void AcompanharEncerramento(WolverineRuntime wolverine)
    {
        wolverine.Tracker.Subscribe(this);
        foreach (IListeningAgent fila in wolverine.Endpoints.ActiveListeners()
            .Where(static f => f.Status is not (ListeningStatus.Stopped or ListeningStatus.GloballyLatched)))
        {
            Gravar(Encerrando, fila.Uri);
        }
    }

    private void Gravar(string evento, Uri? fila = null)
    {
        string linha = string.Create(CultureInfo.InvariantCulture, $"{DateTimeOffset.Now:O}\t{_api}\t{evento}\t{fila}{Environment.NewLine}");
        lock (Gravacao)
        {
            File.AppendAllText(Arquivo, linha);
        }
    }
}
