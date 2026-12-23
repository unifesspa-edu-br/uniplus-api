namespace Unifesspa.UniPlus.Selecao.API.Rotinas;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

/// <summary>Procura, no intervalo configurado, os recursos sem julgamento. Quem consome ignora repetição, e réplicas não se travam.</summary>
internal sealed class RepublicacaoDosRecursosSemJulgamentoHostedService : PeriodicJobHostedService
{
    private readonly RepublicacaoDosRecursosSemJulgamentoOptions _opcoes;

    public RepublicacaoDosRecursosSemJulgamentoHostedService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider,
        IOptions<RepublicacaoDosRecursosSemJulgamentoOptions> options, ILogger<RepublicacaoDosRecursosSemJulgamentoHostedService> logger)
        : base(scopeFactory, timeProvider, logger)
    {
        _opcoes = options.Value;
    }

    protected override string JobName => "envio dos recursos sem julgamento";
    protected override TimeSpan Interval => _opcoes.Intervalo;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ICommandBus bus = services.GetRequiredService<ICommandBus>();
        await bus.Send(new RepublicarRecursosSemJulgamentoCommand(), cancellationToken).ConfigureAwait(false);
    }
}
