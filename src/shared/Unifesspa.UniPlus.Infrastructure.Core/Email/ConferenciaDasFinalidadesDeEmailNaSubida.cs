namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Email;

internal sealed partial class ConferenciaDasFinalidadesDeEmailNaSubida(
    CatalogoDeFinalidadesDeEmail catalogo,
    IEnumerable<IFinalidadesDeEmailDoModulo> modulos,
    IOptions<EmailEntregaOptions> entrega,
    IOptions<EmailSmtpOptions> smtp,
    ILogger<ConferenciaDasFinalidadesDeEmailNaSubida> logger,
    ModulosEmissoresDeEmailEsperados? esperados = null) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        ExigirPrazosCurtosDentroDoGeral();
        if (smtp.Value.EnviosSimultaneos <= EmailSmtpOptions.EnviosDePrazoCurto)
            AvisarSemReserva(logger);

        if (esperados is null) return Task.CompletedTask;
        IEnumerable<string> presentes = modulos.Where(m => m.Finalidades.Count > 0).Select(m => m.Modulo);
        string[] ausentes = esperados.Modulos.Except(presentes, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if (ausentes.Length > 0)
            throw new InvalidOperationException($"Módulos sem contribuição de finalidades de e-mail: {string.Join(", ", ausentes)}.");
        return Task.CompletedTask;
    }

    // Acima do prazo geral, a limpeza daria o pedido por vencido antes do prazo da finalidade.
    private void ExigirPrazosCurtosDentroDoGeral()
    {
        if (catalogo.Todas.Any(finalidade => catalogo.PrazoCurtoDe(finalidade) > entrega.Value.PrazoMaximoPendente))
            throw new InvalidOperationException(
                $"Há e-mail com prazo curto maior que {EmailEntregaOptions.SectionName}:{nameof(EmailEntregaOptions.PrazoMaximoPendente)}.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Envios de e-mail de prazo curto usam a fila comum, sem envios reservados.")]
    private static partial void AvisarSemReserva(ILogger logger);
}
