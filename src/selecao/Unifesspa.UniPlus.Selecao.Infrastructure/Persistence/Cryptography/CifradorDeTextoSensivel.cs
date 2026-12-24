namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class CifradorDeTextoSensivel(IUniPlusEncryptionService cifra) : ICifradorDeTextoSensivel
{
    private readonly CifraDosDadosSensiveis _sensiveis = new(cifra);

    public Task<TextoSensivelCifrado> CifrarAsync(TextoSensivel texto, CancellationToken cancellationToken) =>
        _sensiveis.CifrarAsync(texto.ParaBytes(), TextoSensivelCifrado.Reidratar, cancellationToken);

    public Task<TextoSensivel> DecifrarAsync(TextoSensivelCifrado cifrado, CancellationToken cancellationToken) =>
        _sensiveis.DecifrarAsync(cifrado.ParaBytes(), TextoSensivel.DeBytes, cancellationToken);
}
