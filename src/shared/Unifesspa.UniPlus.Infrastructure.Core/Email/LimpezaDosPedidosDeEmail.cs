namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Hosting;

internal sealed partial class LimpezaDosPedidosDeEmail(
    IRepositorioDosPedidosDeEmail repositorio, IOptions<EmailEntregaOptions> options,
    TimeProvider relogio, MetricasDaFilaDeEmail metricas, ILogger<LimpezaDosPedidosDeEmail> logger,
    IServiceScopeFactory scopeFactory) : PeriodicJobHostedService(scopeFactory, relogio, logger)
{
    private readonly TimeProvider _relogio = relogio;
    private readonly ILogger<LimpezaDosPedidosDeEmail> _logger = logger;

    protected override string JobName => "limpeza dos pedidos de e-mail";

    protected override TimeSpan Interval => options.Value.IntervaloDaLimpeza;

    protected override Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ExecutarAsync(cancellationToken);

    internal async Task ExecutarAsync(CancellationToken ct)
    {
        DateTimeOffset agora = _relogio.GetUtcNow();
        EmailEntregaOptions prazos = options.Value;
        await ExecutarRegraAsync("reservas_vencidas", () => repositorio.MarcarReservasVencidasComoIncertoAsync(agora, ct), ct).ConfigureAwait(false);
        await ExecutarRegraAsync("pendentes", () => repositorio.ExpirarPendentesAsync(LimitesDoPedidoDeEmail.LimiteDeExpiracaoDoPedido(agora, prazos.PrazoMaximoPendente), agora, ct), ct).ConfigureAwait(false);
        await ExecutarRegraAsync("falhos", () => repositorio.LimparFalhosAsync(agora - prazos.RetencaoDoConteudoFalho, agora, ct), ct).ConfigureAwait(false);
        await ExecutarRegraAsync("incertos", () => repositorio.LimparIncertoAsync(agora - prazos.RetencaoDoConteudoComAceiteIncerto, agora, ct), ct).ConfigureAwait(false);
        await ExecutarRegraAsync("aceitos", () => repositorio.ExcluirAceitosAsync(agora - prazos.GuardaDoRegistroAposAceite, agora, ct), ct).ConfigureAwait(false);
    }

    private async Task ExecutarRegraAsync(string regra, Func<Task<int>> executar, CancellationToken ct)
    {
        try
        {
            int quantidade = await executar().ConfigureAwait(false);
            metricas.RegistrarLimpeza(regra, quantidade);
            LogLimpeza(_logger, regra, quantidade);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (FalhasEsperadasDoBancoDoPedidoDeEmail.Eh(ex)) { LogErro(_logger, ex.GetType().Name); }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Limpeza de pedidos de e-mail: regra {Regra}, quantidade {Quantidade}")]
    private static partial void LogLimpeza(ILogger logger, string regra, int quantidade);

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha na limpeza de pedidos de e-mail: {TipoDoErro}")]
    private static partial void LogErro(ILogger logger, string tipoDoErro);
}
