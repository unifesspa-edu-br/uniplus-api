namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

/// <summary>A cifra individual dos dados sensíveis da Seleção, com a chave deles, para os cifradores de cada tipo de dado.</summary>
internal sealed class CifraDosDadosSensiveis(IUniPlusEncryptionService cifra)
{
    internal async Task<T> CifrarAsync<T>(byte[] emClaro, Func<byte[], T> reidratar, CancellationToken cancellationToken) =>
        reidratar(await cifra.EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, emClaro, cancellationToken).ConfigureAwait(false));

    internal async Task<T> DecifrarAsync<T>(byte[] cifrado, Func<byte[], T> ler, CancellationToken cancellationToken) =>
        ler(await cifra.DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, cifrado, cancellationToken).ConfigureAwait(false));
}
