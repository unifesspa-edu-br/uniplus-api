namespace Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

/// <summary>Operação do Transit engine para a qual uma chave do Vault é usada.</summary>
public enum UsoDaChaveDoVault
{
    /// <summary>Cifrar um valor e decifrá-lo depois.</summary>
    CifrarEDecifrar,

    /// <summary>Calcular o HMAC de um valor, sem poder recuperá-lo.</summary>
    CalcularHmac,
}
