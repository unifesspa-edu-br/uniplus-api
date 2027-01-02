namespace Unifesspa.UniPlus.Verificador.UnitTests;

using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Verificador.Antivirus;
using Unifesspa.UniPlus.Verificador.Armazenamento;
using Unifesspa.UniPlus.Verificador.Configuracao;
using Unifesspa.UniPlus.Verificador.Contratos;
using Unifesspa.UniPlus.Verificador.Observabilidade;
using Unifesspa.UniPlus.Verificador.Verificacao;

using Wolverine;
using Wolverine.Runtime.Handlers;

/// <summary>
/// O verificador com a configuração de produção do Wolverine, o pedido numa fila local e o cliente real do clamd
/// ligado a um servidor que aceita a conexão e nunca responde.
/// </summary>
internal sealed class VerificadorComAntivirusSemResposta : IAsyncDisposable
{
    private static readonly TimeSpan EsperaMaximaDoTeste = TimeSpan.FromSeconds(20);

    private readonly TcpListener _servidor;
    private readonly AntivirusObservado _antivirus;
    private readonly IHost _host;

    private VerificadorComAntivirusSemResposta(int prazoDoAntivirusEmSegundos, TimeSpan? prazoPadraoDoWolverine)
    {
        _servidor = new TcpListener(IPAddress.Loopback, 0);
        _servidor.Start();
        VerificadorOptions opcoes = Opcoes(((IPEndPoint)_servidor.LocalEndpoint).Port, prazoDoAntivirusEmSegundos);
        _antivirus = new AntivirusObservado(new ClamdClient(Options.Create(opcoes)));
        _host = Montar(opcoes, _antivirus, prazoPadraoDoWolverine);
    }

    public HandlerGraph Cadeias => _host.Services.GetRequiredService<HandlerGraph>();

    public static async Task<VerificadorComAntivirusSemResposta> IniciarAsync(
        int prazoDoAntivirusEmSegundos = 1,
        TimeSpan? prazoPadraoDoWolverine = null)
    {
        VerificadorComAntivirusSemResposta verificador = new(prazoDoAntivirusEmSegundos, prazoPadraoDoWolverine);
        await verificador._host.StartAsync();
        return verificador;
    }

    public async Task PublicarPedidoAsync() =>
        await _host.Services.GetRequiredService<IMessageBus>().PublishAsync(Cenario.Pedido());

    public Task EsperarChamadaAoAntivirusAsync() => _antivirus.Chamado.WaitAsync(EsperaMaximaDoTeste);

    public async Task<Exception> ProximaFalhaDoAntivirusAsync() =>
        await _antivirus.Falhas.ReadAsync().AsTask().WaitAsync(EsperaMaximaDoTeste);

    public Task PararAsync() => _host.StopAsync();

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
        _servidor.Dispose();
    }

    private static VerificadorOptions Opcoes(int porta, int prazoDoAntivirusEmSegundos) => new()
    {
        RabbitMq = { Host = "rabbit" },
        Clamd = { Port = porta, TimeoutSegundos = prazoDoAntivirusEmSegundos },
    };

    private static IHost Montar(VerificadorOptions opcoes, IClamd antivirus, TimeSpan? prazoPadraoDoWolverine) =>
        Host.CreateDefaultBuilder()
            .ConfigureServices(servicos => RegistrarDependencias(servicos, opcoes, antivirus))
            .UseWolverine(wolverine => ConfigurarComFilaLocal(wolverine, opcoes, prazoPadraoDoWolverine))
            .Build();

    private static void RegistrarDependencias(IServiceCollection servicos, VerificadorOptions opcoes, IClamd antivirus)
    {
        ArmazenamentoFalso armazenamento = new() { Envio = Cenario.EnvioComETag(Cenario.ETag), Conteudo = Cenario.Fixture("sem-senha.pdf") };
        servicos.AddSingleton<IArmazenamentoPorDestino>(new UmArmazenamentoParaTodos(armazenamento));
        servicos.AddSingleton<IConferenciaDaSenhaDoPdf>(new SenhaFalsa());
        servicos.AddSingleton(Options.Create(opcoes));
        servicos.AddSingleton(antivirus);
        servicos.AddSingleton(new MetricasDoVerificador(TimeProvider.System));
        servicos.DisableAllExternalWolverineTransports();
    }

    private static void ConfigurarComFilaLocal(WolverineOptions wolverine, VerificadorOptions opcoes, TimeSpan? prazoPadraoDoWolverine)
    {
        ConfiguracaoDoWolverine.Configurar(wolverine, opcoes);
        wolverine.Discovery.DisableConventionalDiscovery().IncludeType<VerificarArquivoHandler>();
        wolverine.PublishMessage<PedidoDeVerificacaoDeArquivo>().ToLocalQueue("pedidos-de-teste");
        wolverine.DefaultExecutionTimeout = prazoPadraoDoWolverine ?? wolverine.DefaultExecutionTimeout;
    }

    private sealed class AntivirusObservado(IClamd antivirus) : IClamd
    {
        private readonly TaskCompletionSource _chamado = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Channel<Exception> _falhas = Channel.CreateUnbounded<Exception>();

        public Task Chamado => _chamado.Task;

        public ChannelReader<Exception> Falhas => _falhas.Reader;

        public async Task<ResultadoDoClamd> VerificarAsync(Stream conteudo, CancellationToken cancellationToken)
        {
            _chamado.TrySetResult();
            try
            {
                return await antivirus.VerificarAsync(conteudo, cancellationToken);
            }
            catch (Exception falha)
            {
                _falhas.Writer.TryWrite(falha);
                throw;
            }
        }

        public Task<DateTimeOffset> LerDataDaBaseAsync(CancellationToken cancellationToken) => antivirus.LerDataDaBaseAsync(cancellationToken);
    }
}
