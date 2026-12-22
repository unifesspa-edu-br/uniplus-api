namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

using System.Security.Cryptography;
using System.Text;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

/// <summary>
/// Cifra o conteúdo sensível de um registro e o prende a ele: o HMAC cobre o tipo e o identificador do registro junto
/// com o conteúdo, e o valor cifrado copiado de outro registro é recusado na leitura.
/// </summary>
/// <remarks>O tipo do registro entra no HMAC gravado: mudar o texto dele torna ilegível o que já está no banco.</remarks>
internal sealed class CifraPresaAoRegistro
{
    private readonly IUniPlusEncryptionService _encryption;
    private readonly IUniPlusBlindIndexService _blindIndex;
    private readonly string _tipoDoRegistro;

    public CifraPresaAoRegistro(IUniPlusEncryptionService encryption, IUniPlusBlindIndexService blindIndex, string tipoDoRegistro)
    {
        ArgumentNullException.ThrowIfNull(encryption);
        ArgumentNullException.ThrowIfNull(blindIndex);
        ArgumentException.ThrowIfNullOrWhiteSpace(tipoDoRegistro);

        _encryption = encryption;
        _blindIndex = blindIndex;
        _tipoDoRegistro = tipoDoRegistro;
    }

    public async Task<ConteudoCifradoDoRegistro> CifrarAsync(Guid registroId, byte[] conteudo, CancellationToken cancellationToken)
    {
        byte[] cifrado = await _encryption
            .EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, conteudo, cancellationToken).ConfigureAwait(false);
        return new ConteudoCifradoDoRegistro(cifrado, await HmacAsync(registroId, conteudo, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Devolve o conteúdo decifrado; lança exceção se ele não pertencer ao registro.</summary>
    public async Task<byte[]> DecifrarAsync(Guid registroId, ConteudoCifradoDoRegistro gravado, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(gravado);

        byte[] conteudo = await _encryption
            .DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, gravado.Cifrado, cancellationToken).ConfigureAwait(false);
        byte[] esperado = await HmacAsync(registroId, conteudo, cancellationToken).ConfigureAwait(false);
        return CryptographicOperations.FixedTimeEquals(gravado.Hmac, esperado)
            ? conteudo
            : throw new InvalidOperationException(
                $"Os dados sensíveis gravados em {_tipoDoRegistro} {registroId} não pertencem a esse registro: o vínculo não confere.");
    }

    private Task<byte[]> HmacAsync(Guid registroId, byte[] conteudo, CancellationToken cancellationToken) =>
        _blindIndex.ComputarAsync(
            SelecaoEncryptionKeys.SensiveisHmac,
            (byte[])[.. Encoding.UTF8.GetBytes($"{_tipoDoRegistro}:{registroId:D}:"), .. conteudo],
            cancellationToken);
}
