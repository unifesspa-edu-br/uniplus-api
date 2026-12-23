namespace Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

/// <summary>Uma chave do Transit engine e a operação para a qual a API a usa.</summary>
internal sealed record ChaveDoVault(string Nome, UsoDaChaveDoVault Uso);
