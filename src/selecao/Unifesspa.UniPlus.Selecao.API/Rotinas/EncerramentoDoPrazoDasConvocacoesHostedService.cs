namespace Unifesspa.UniPlus.Selecao.API.Rotinas;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

internal sealed class EncerramentoDoPrazoDasConvocacoesHostedService : PeriodicJobHostedService
{
    private readonly EncerramentoDoPrazoOptions _opcoes;

    public EncerramentoDoPrazoDasConvocacoesHostedService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider,
        IOptions<EncerramentoDoPrazoOptions> options, ILogger<EncerramentoDoPrazoDasConvocacoesHostedService> logger)
        : base(scopeFactory, timeProvider, logger)
    {
        _opcoes = options.Value;
    }

    protected override string JobName => "encerramento do prazo dos formulários das convocações";
    protected override TimeSpan Interval => _opcoes.Intervalo;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ICommandBus bus = services.GetRequiredService<ICommandBus>();
        await bus.Send(new EncerrarPrazosDasConvocacoesCommand(), cancellationToken).ConfigureAwait(false);
    }
}
