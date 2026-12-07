namespace Unifesspa.UniPlus.Configuracao.API.Rotinas;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Hosting;

internal sealed class RemocaoDeModelosPendentesVencidosHostedService(
    IServiceScopeFactory scopeFactory, TimeProvider clock, IOptions<RemocaoDeModelosPendentesOptions> options,
    ILogger<RemocaoDeModelosPendentesVencidosHostedService> logger) : PeriodicJobHostedService(scopeFactory, clock, logger)
{
    protected override string JobName => "remoção dos envios pendentes de modelos de documento";
    protected override TimeSpan Interval => options.Value.Intervalo;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        IModeloDeDocumentoRepository modelos = services.GetRequiredService<IModeloDeDocumentoRepository>();
        RemocaoDeEnviosPendentesVencidos remocao = services.GetRequiredService<RemocaoDeEnviosPendentesVencidos>();
        await remocao.RemoverAsync([new(modelos, static (_, _) => Task.CompletedTask)], cancellationToken).ConfigureAwait(false);
    }
}
