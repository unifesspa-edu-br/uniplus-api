namespace Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Kernel.Extensions;

/// <summary>
/// Configuração do cache de idempotência (ADR-0027). Bind a partir da seção
/// <c>UniPlus:Idempotency</c>; defaults sensatos garantem que projetos sem
/// configuração explícita rodam imediatamente.
/// </summary>
public sealed record IdempotencyOptions
{
    public const string SectionName = "UniPlus:Idempotency";

    /// <summary>
    /// Nome de chave usada para cifrar response body via IUniPlusEncryptionService.
    /// Default alinhado com a key canônica provisionada pelo chart
    /// <c>platform/vault-transit-bootstrap</c> do uniplus-infra (uniplus-infra#219):
    /// <c>uniplus-idempotency-aesgcm</c>. A policy <c>uniplus-api-transit</c> da
    /// role <c>uniplus-api</c> só permite update em encrypt/decrypt desta chave
    /// específica — qualquer nome diferente retorna 403 permission denied.
    /// </summary>
    [ChaveDoVault(UsoDaChaveDoVault.CifrarEDecifrar)]
    public const string EncryptionKeyName = "uniplus-idempotency-aesgcm";

    /// <summary>
    /// TTL da entrada do cache. ADR-0027 fixa 24h como teto. Configurado em qualquer precisão, é guardado em
    /// microssegundos inteiros, a precisão do banco.
    /// </summary>
    public TimeSpan Ttl { get; init => field = value.TruncadoEmMicrossegundos(); } = TimeSpan.FromHours(24);

    /// <summary>Limita a duração do pedido aceito, mesmo após o cancelamento pelo cliente.</summary>
    public TimeSpan PrazoDaOperacao { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>Prazo para recuperar uma reserva abandonada.</summary>
    public TimeSpan PrazoDeRecuperacao { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Limita a espera pela cifra ou decifra, pois o cliente do Vault não repassa o token de cancelamento. É a espera
    /// total da idempotência; cada chamada ao Vault tem o limite próprio em EncryptionOptions.TempoLimiteDaChamadaAoVault.
    /// </summary>
    public TimeSpan PrazoDaCifra { get; init; } = TimeSpan.FromSeconds(10);
}
