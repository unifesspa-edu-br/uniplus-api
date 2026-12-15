namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.Hosting;

internal sealed class ConferenciaDasFinalidadesDeEmailNaSubida(CatalogoDeFinalidadesDeEmail catalogo) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = catalogo;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
