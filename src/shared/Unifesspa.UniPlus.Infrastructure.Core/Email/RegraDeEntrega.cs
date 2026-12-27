namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Unifesspa.UniPlus.Application.Abstractions.Email;

using Wolverine;

/// <summary>
/// Até quando um pedido de e-mail pode ser enviado e por qual fila ele sai. A finalidade de prazo curto
/// pode ter fila e envios próprios, para não esperar atrás dos avisos enviados em quantidade.
/// </summary>
internal readonly record struct RegraDeEntrega(TimeSpan Prazo, string? FilaPropria)
{
    public static RegraDeEntrega Da(CatalogoDeFinalidadesDeEmail catalogo, string finalidade, TimeSpan prazoGeral, int envios) =>
        new(catalogo.PrazoCurtoDe(finalidade) ?? prazoGeral, FilaPropriaDe(catalogo, finalidade, envios));

    /// <summary>A fila da finalidade de prazo curto; nula quando o pedido sai pela fila comum.</summary>
    public static string? FilaPropriaDe(CatalogoDeFinalidadesDeEmail catalogo, string finalidade, int envios) =>
        envios <= EmailSmtpOptions.EnviosDePrazoCurto || catalogo.PrazoCurtoDe(finalidade) is null
            ? null : EnvioDeEmailServiceCollectionExtensions.FilaDePrazoCurto;

    public object Agendar(EntregarEmail mensagem, DateTimeOffset quando)
    {
        DeliveryMessage<EntregarEmail> agendada = mensagem.ScheduledAt(quando);
        return FilaPropria is { } fila ? agendada.ToEndpoint(fila) : (object)agendada;
    }
}
