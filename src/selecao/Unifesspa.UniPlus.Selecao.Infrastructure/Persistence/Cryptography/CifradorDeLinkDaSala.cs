namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class CifradorDeLinkDaSala(IUniPlusEncryptionService cifra) : ICifradorDeLinkDaSala
{
    private readonly CifraDosDadosSensiveis _sensiveis = new(cifra);

    public Task<LinkDaSalaCifrado> CifrarAsync(LinkDaSala link, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(link);
        return _sensiveis.CifrarAsync(link.ParaBytes(), LinkDaSalaCifrado.Reidratar, cancellationToken);
    }

    public Task<LinkDaSala> DecifrarAsync(LinkDaSalaCifrado cifrado, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        return _sensiveis.DecifrarAsync(cifrado.ParaBytes(), LinkDaSala.DeBytes, cancellationToken);
    }
}
