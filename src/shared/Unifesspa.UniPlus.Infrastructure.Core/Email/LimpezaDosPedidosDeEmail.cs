namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

internal sealed partial class LimpezaDosPedidosDeEmail(
    IRepositorioDosPedidosDeEmail repositorio, IOptions<EmailEntregaOptions> options,
    TimeProvider relogio, MetricasDaFilaDeEmail metricas, ILogger<LimpezaDosPedidosDeEmail> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(options.Value.IntervaloDaLimpeza, relogio);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            await ExecutarAsync(stoppingToken).ConfigureAwait(false);
        }
    }

    internal async Task ExecutarAsync(CancellationToken ct)
    {
        DateTimeOffset agora = relogio.GetUtcNow();
        EmailEntregaOptions prazos = options.Value;
        await ExecutarRegraAsync("reservas_vencidas", () => repositorio.MarcarReservasVencidasComoIncertoAsync(agora, ct), ct).ConfigureAwait(false);
        await ExecutarRegraAsync("pendentes", () => repositorio.ExpirarPendentesAsync(agora - prazos.PrazoMaximoPendente, agora, ct), ct).ConfigureAwait(false);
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
            LogLimpeza(logger, regra, quantidade);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) { LogErro(logger, ex.GetType().Name); }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Limpeza de pedidos de e-mail: regra {Regra}, quantidade {Quantidade}")]
    private static partial void LogLimpeza(ILogger logger, string regra, int quantidade);

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha na limpeza de pedidos de e-mail: {TipoDoErro}")]
    private static partial void LogErro(ILogger logger, string tipoDoErro);
}
