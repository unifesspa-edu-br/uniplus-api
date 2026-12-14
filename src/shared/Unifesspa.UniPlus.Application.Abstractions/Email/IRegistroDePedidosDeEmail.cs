namespace Unifesspa.UniPlus.Application.Abstractions.Email;

public interface IRegistroDePedidosDeEmail
{
    Task<IReadOnlyList<object>> ConverterAsync(IEnumerable<object> mensagens, CancellationToken ct);

    Task<IReadOnlyList<EntregarEmail>> RegistrarAsync(IReadOnlyList<EnviarEmail> emails, CancellationToken ct);
}
