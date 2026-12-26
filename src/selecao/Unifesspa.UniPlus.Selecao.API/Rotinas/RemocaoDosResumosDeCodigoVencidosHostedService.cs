namespace Unifesspa.UniPlus.Selecao.API.Rotinas;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Infrastructure.Core.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Apaga, a cada hora, o resumo dos códigos de confirmação de endereço que venceram sem serem usados. Com mais de uma
/// réplica, cada uma executa a sua, e a que chega depois não encontra o que apagar.
/// </summary>
internal sealed partial class RemocaoDosResumosDeCodigoVencidosHostedService : PeriodicJobHostedService
{
    private static readonly TimeSpan IntervaloDaRemocao = TimeSpan.FromHours(1);

    private readonly TimeProvider _relogio;
    private readonly ILogger<RemocaoDosResumosDeCodigoVencidosHostedService> _logger;

    public RemocaoDosResumosDeCodigoVencidosHostedService(
        IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<RemocaoDosResumosDeCodigoVencidosHostedService> logger)
        : base(scopeFactory, timeProvider, logger)
    {
        _relogio = timeProvider;
        _logger = logger;
    }

    protected override string JobName => "remoção dos resumos de código de confirmação vencidos";

    protected override TimeSpan Interval => IntervaloDaRemocao;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        IConfirmacaoDoEmailDaBancaRepository confirmacoes = services.GetRequiredService<IConfirmacaoDoEmailDaBancaRepository>();
        int apagados = await confirmacoes.ApagarResumosVencidosAsync(_relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (apagados > 0)
        {
            LogResumosApagados(_logger, apagados);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Apagados {Quantidade} resumos de código de confirmação vencidos.")]
    private static partial void LogResumosApagados(ILogger logger, int quantidade);
}
