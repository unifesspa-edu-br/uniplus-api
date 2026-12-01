namespace Unifesspa.UniPlus.Selecao.API.Rotinas;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

internal sealed class EncerramentoDoPrazoHostedService : PeriodicJobHostedService
{
    private readonly EncerramentoDoPrazoOptions _opcoes;

    public EncerramentoDoPrazoHostedService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider,
        IOptions<EncerramentoDoPrazoOptions> options, ILogger<EncerramentoDoPrazoHostedService> logger)
        : base(scopeFactory, timeProvider, logger)
    {
        _opcoes = options.Value;
    }

    protected override string JobName => "encerramento do prazo dos formulários";
    protected override TimeSpan Interval => _opcoes.Intervalo;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ICommandBus bus = services.GetRequiredService<ICommandBus>();
        await bus.Send(new EncerrarPrazosVencidosCommand(), cancellationToken).ConfigureAwait(false);
    }
}
