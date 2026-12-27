namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

/// <summary>Colhe logs, mensagens da fila, rastros e métricas durante o percurso de teste.</summary>
internal sealed class RegistrosDoPercursoDeTeste : IDisposable
{
    private readonly LogsCapturados _logs = new();
    private readonly MensagensNaConfirmacao _mensagens = new();
    private readonly ConcurrentQueue<string> _rastros = new();
    private readonly ConcurrentQueue<string> _medidas = new();
    private readonly ActivityListener _rastreador = new();
    private readonly MeterListener _medidor = new();

    internal RegistrosDoPercursoDeTeste()
    {
        _rastreador.ShouldListenTo = static _ => true;
        _rastreador.Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded;
        _rastreador.SampleUsingParentId = static (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllDataAndRecorded;
        _rastreador.ActivityStopped = RegistrarRastro;
        ActivitySource.AddActivityListener(_rastreador);
        IniciarMedidor();
    }

    internal WebApplicationFactory<HostAssemblyMarker> Instalar(CandidataInscritaDeTeste candidata)
    {
        WebApplicationFactory<HostAssemblyMarker> host = candidata.HostComInterceptador(_mensagens)
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(
                ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(_logs)))));
        _ = host.Services;
        return host;
    }

    internal IReadOnlyDictionary<string, IReadOnlyCollection<string>> PorLugar()
    {
        _medidor.RecordObservableInstruments();
        return new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["log"] = _logs.Mensagens.ToArray(),
            ["mensagem da fila"] = _mensagens.Registros,
            ["rastro"] = _rastros.ToArray(),
            ["métrica"] = _medidas.ToArray(),
        };
    }

    internal IReadOnlyList<string> LugaresCom(string marcador) =>
        [.. PorLugar().Where(lugar => lugar.Value.Any(registro => registro.Contains(marcador, StringComparison.OrdinalIgnoreCase)))
            .Select(lugar => lugar.Key)];

    public void Dispose()
    {
        _rastreador.Dispose();
        _medidor.Dispose();
    }

    private void IniciarMedidor()
    {
        _medidor.InstrumentPublished = static (instrumento, ouvinte) => ouvinte.EnableMeasurementEvents(instrumento);
        _medidor.SetMeasurementEventCallback<byte>(RegistrarMedida);
        _medidor.SetMeasurementEventCallback<short>(RegistrarMedida);
        _medidor.SetMeasurementEventCallback<int>(RegistrarMedida);
        _medidor.SetMeasurementEventCallback<long>(RegistrarMedida);
        _medidor.SetMeasurementEventCallback<float>(RegistrarMedida);
        _medidor.SetMeasurementEventCallback<double>(RegistrarMedida);
        _medidor.SetMeasurementEventCallback<decimal>(RegistrarMedida);
        _medidor.Start();
    }

    private void RegistrarRastro(Activity atividade)
    {
        _rastros.Enqueue(atividade.DisplayName);
        _rastros.Enqueue(atividade.OperationName);
        _rastros.Enqueue(atividade.StatusDescription ?? string.Empty);
        RegistrarPares(atividade.TagObjects.Concat(atividade.Links.SelectMany(static ligacao => ligacao.Tags ?? [])));
        foreach (KeyValuePair<string, string?> item in atividade.Baggage)
        {
            _rastros.Enqueue($"{item.Key}={item.Value}");
        }

        foreach (ActivityEvent evento in atividade.Events)
        {
            _rastros.Enqueue(evento.Name);
            RegistrarPares(evento.Tags);
        }
    }

    private void RegistrarPares(IEnumerable<KeyValuePair<string, object?>> etiquetas)
    {
        foreach (KeyValuePair<string, object?> etiqueta in etiquetas)
        {
            _rastros.Enqueue($"{etiqueta.Key}={etiqueta.Value}");
        }
    }

    private void RegistrarMedida<T>(Instrument instrumento, T medida, ReadOnlySpan<KeyValuePair<string, object?>> etiquetas, object? estado)
        where T : struct
    {
        _medidas.Enqueue(instrumento.Name);
        foreach (KeyValuePair<string, object?> etiqueta in etiquetas)
            _medidas.Enqueue($"{etiqueta.Key}={etiqueta.Value}");
    }
}

/// <summary>Colhe as mensagens presentes nas filas durante a confirmação das transações.</summary>
internal sealed class MensagensNaConfirmacao : DbTransactionInterceptor
{
    private const string Consulta = """
        SELECT message_type, body FROM wolverine.wolverine_outgoing_envelopes
        UNION ALL
        SELECT message_type, body FROM wolverine.wolverine_incoming_envelopes
        """;

    private readonly ConcurrentDictionary<string, bool> _registros = new();

    internal IReadOnlyCollection<string> Registros => _registros.Keys.ToArray();

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        await using DbCommand comando = transaction.Connection!.CreateCommand();
        comando.Transaction = transaction;
        comando.CommandText = Consulta;
        await using DbDataReader leitor = await comando.ExecuteReaderAsync(cancellationToken);
        while (await leitor.ReadAsync(cancellationToken))
        {
            string corpo = Encoding.UTF8.GetString(leitor.GetFieldValue<byte[]>(1));
            _registros.TryAdd($"{leitor.GetString(0)}: {corpo}", true);
        }
        return result;
    }
}
