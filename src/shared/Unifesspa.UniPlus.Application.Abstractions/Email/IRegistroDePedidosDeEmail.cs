namespace Unifesspa.UniPlus.Application.Abstractions.Email;

public interface IRegistroDePedidosDeEmail
{
    Task<IReadOnlyList<EntregarEmail>> RegistrarAsync(IReadOnlyList<EnviarEmail> emails, CancellationToken ct);
}
