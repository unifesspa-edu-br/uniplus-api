namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class CifradorDeTextoSensivel(IUniPlusEncryptionService cifra) : ICifradorDeTextoSensivel
{
    public async Task<TextoSensivelCifrado> CifrarAsync(TextoSensivel texto, CancellationToken cancellationToken) =>
        TextoSensivelCifrado.Reidratar(await cifra.EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, texto.ParaBytes(), cancellationToken).ConfigureAwait(false));

    public async Task<TextoSensivel> DecifrarAsync(TextoSensivelCifrado cifrado, CancellationToken cancellationToken) =>
        TextoSensivel.DeBytes(await cifra.DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, cifrado.ParaBytes(), cancellationToken).ConfigureAwait(false));
}
