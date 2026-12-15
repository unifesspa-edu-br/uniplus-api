namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Application.Abstractions.Email;

internal sealed class ConferenciaDasFinalidadesDeEmailNaSubida(
    CatalogoDeFinalidadesDeEmail catalogo,
    IEnumerable<IFinalidadesDeEmailDoModulo> modulos,
    ModulosEmissoresDeEmailEsperados? esperados = null) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = catalogo;
        if (esperados is null) return Task.CompletedTask;
        IEnumerable<string> presentes = modulos.Where(m => m.Finalidades.Count > 0).Select(m => m.Modulo);
        string[] ausentes = esperados.Modulos.Except(presentes, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if (ausentes.Length > 0)
            throw new InvalidOperationException($"Módulos sem contribuição de finalidades de e-mail: {string.Join(", ", ausentes)}.");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
