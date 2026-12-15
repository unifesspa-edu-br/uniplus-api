namespace Unifesspa.UniPlus.Application.Abstractions.Email;

public interface IRegistroDePedidosDeEmail
{
    Task<IReadOnlyList<object>> ConverterAsync(IEnumerable<object> mensagens, CancellationToken ct);

    Task<IReadOnlyList<EntregarEmail>> RegistrarAsync(IReadOnlyList<EnviarEmail> emails, CancellationToken ct);

    /// <summary>
    /// Cancela, na transação do chamador, os pedidos ainda pendentes cujo envio não começou, e descarta o conteúdo cifrado deles.
    /// Pedido cujo envio já começou não é alterado. Devolve quantos pedidos foram cancelados.
    /// </summary>
    Task<int> CancelarNaoIniciadosAsync(IReadOnlyCollection<Guid> pedidos, CancellationToken ct);
}
