namespace Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using VaultSharp;
using VaultSharp.V1.Commons;
using VaultSharp.V1.SecretsEngines.Transit;

/// <summary>
/// Implementação de produção do índice cego via HMAC do Vault transit engine
/// (<c>transit/hmac/&lt;keyName&gt;/sha2-256</c>). A chave nunca sai do Vault.
/// </summary>
internal sealed partial class VaultTransitBlindIndexService : VaultConnectedCryptographyServiceBase, IUniPlusBlindIndexService
{
    private readonly string _transitMount;
    private readonly EncryptionOptions _options;
    private readonly ILogger<VaultTransitBlindIndexService> _logger;

    public VaultTransitBlindIndexService(IOptions<EncryptionOptions> options, ILogger<VaultTransitBlindIndexService> logger)
        : base(RequireOptions(options))
    {
        ArgumentNullException.ThrowIfNull(logger);

        _logger = logger;
        _transitMount = options.Value.VaultTransitMount;
        _options = options.Value;
    }

    public async Task<byte[]> ComputarAsync(string keyName, ReadOnlyMemory<byte> valor, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(keyName);

        // VaultSharp 1.17.5.1 Transit não expõe CancellationToken — parâmetro recebido mas não propagável.
        return await ExecutarOperacaoDeCifraAsync(_logger, keyName, vault => CalcularHmacNoVaultAsync(vault, keyName, valor))
            .ConfigureAwait(false);
    }

    private async Task<byte[]> CalcularHmacNoVaultAsync(VaultClient vault, string keyName, ReadOnlyMemory<byte> valor)
    {
        HmacRequestOptions pedido = new()
        {
            Base64EncodedInput = Convert.ToBase64String(valor.Span),
            // Versão fixa (ADR-0121): nunca acompanha a versão mais recente da chave —
            // trocar exige o procedimento de rotação (recálculo de todos os índices),
            // nunca um efeito colateral de rotacionar a chave no Vault.
            KeyVersion = _options.ResolveBlindIndexKeyVersion(keyName),
        };
        Secret<HmacResponse> resposta = await vault.V1.Secrets.Transit
            .GenerateHmacAsync(keyName, pedido, _transitMount)
            .ConfigureAwait(false);

        LogComputado(_logger, keyName);
        return DecodificarHmac(resposta.Data.Hmac);
    }

    // O Vault devolve o HMAC prefixado com a versão da chave (ex.: "vault:v1:<base64>") — a
    // issue pede o índice gravado sem esse prefixo, só o valor em si.
    private static byte[] DecodificarHmac(string hmac)
    {
        int ultimoDoisPontos = hmac.LastIndexOf(':');
        string base64 = ultimoDoisPontos >= 0 ? hmac[(ultimoDoisPontos + 1)..] : hmac;
        return Convert.FromBase64String(base64);
    }

    private static EncryptionOptions RequireOptions(IOptions<EncryptionOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.Value;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Índice cego Vault computado para chave '{KeyName}'")]
    private static partial void LogComputado(ILogger logger, string keyName);
}
