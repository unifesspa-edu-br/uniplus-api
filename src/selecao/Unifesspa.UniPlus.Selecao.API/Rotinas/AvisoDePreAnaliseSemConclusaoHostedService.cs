namespace Unifesspa.UniPlus.Selecao.API.Rotinas;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

internal sealed class AvisoDePreAnaliseSemConclusaoHostedService : PeriodicJobHostedService
{
    private readonly AvisoDePreAnaliseSemConclusaoOptions _opcoes;

    public AvisoDePreAnaliseSemConclusaoHostedService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider,
        IOptions<AvisoDePreAnaliseSemConclusaoOptions> options, ILogger<AvisoDePreAnaliseSemConclusaoHostedService> logger)
        : base(scopeFactory, timeProvider, logger)
    {
        _opcoes = options.Value;
    }

    protected override string JobName => "aviso das pré-análises sem conclusão";
    protected override TimeSpan Interval => _opcoes.Intervalo;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ICommandBus bus = services.GetRequiredService<ICommandBus>();
        await bus.Send(new AvisarPreAnalisesSemConclusaoCommand(), cancellationToken).ConfigureAwait(false);
    }
}
