namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Unifesspa.UniPlus.Application.Abstractions.Email;

public interface IRegistroDeAceiteIncertoDeEmail
{
    Task<bool> RegistrarComAceiteIncertoAsync(EnviarEmail email, CancellationToken ct);
}
