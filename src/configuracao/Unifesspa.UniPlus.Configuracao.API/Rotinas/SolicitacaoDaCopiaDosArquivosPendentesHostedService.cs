namespace Unifesspa.UniPlus.Configuracao.API.Rotinas;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Hosting;

internal sealed class SolicitacaoDaCopiaDosArquivosPendentesHostedService(
    IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<SolicitacaoDaCopiaDosArquivosPendentesHostedService> logger)
    : PeriodicJobHostedService(scopeFactory, timeProvider, logger)
{
    private const int IntervaloEmMinutos = 15;
    protected override string JobName => "solicitação da cópia dos arquivos pendentes";
    protected override TimeSpan Interval => TimeSpan.FromMinutes(IntervaloEmMinutos);

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ICommandBus bus = services.GetRequiredService<ICommandBus>();
        await bus.Send(new SolicitarCopiaDosArquivosPendentesCommand(), cancellationToken).ConfigureAwait(false);
    }
}
