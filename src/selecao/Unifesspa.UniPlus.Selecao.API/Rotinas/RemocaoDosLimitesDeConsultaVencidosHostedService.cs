namespace Unifesspa.UniPlus.Selecao.API.Rotinas;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Remove as contagens de consulta de conta com o período vencido, no intervalo de
/// <see cref="RemocaoDosLimitesDeConsultaVencidosOptions"/>. Com mais de uma réplica, cada uma executa a sua: a remoção
/// pula a linha que uma reserva está atualizando e confere a condição de novo na versão confirmada, e a réplica que chega
/// depois não remove nada.
/// </summary>
internal sealed partial class RemocaoDosLimitesDeConsultaVencidosHostedService : PeriodicJobHostedService
{
    private readonly TimeSpan _intervalo;
    private readonly ILogger<RemocaoDosLimitesDeConsultaVencidosHostedService> _logger;

    public RemocaoDosLimitesDeConsultaVencidosHostedService(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        IOptions<RemocaoDosLimitesDeConsultaVencidosOptions> options,
        ILogger<RemocaoDosLimitesDeConsultaVencidosHostedService> logger)
        : base(scopeFactory, timeProvider, logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _intervalo = options.Value.Intervalo;
        _logger = logger;
    }

    protected override string JobName => "remoção das contagens de consulta de conta vencidas";

    protected override TimeSpan Interval => _intervalo;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        IRemocaoDosLimitesDeConsultaVencidos remocao = services.GetRequiredService<IRemocaoDosLimitesDeConsultaVencidos>();
        int removidas = await remocao.RemoverVencidosAsync(cancellationToken).ConfigureAwait(false);
        if (removidas > 0)
        {
            LogContagensRemovidas(_logger, removidas);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Removidas {Quantidade} contagens de consulta de conta vencidas.")]
    private static partial void LogContagensRemovidas(ILogger logger, int quantidade);
}
