namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Cryptography;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

/// <summary>
/// Nomes de chave usados pelo módulo Configuração em <c>IUniPlusEncryptionService</c> e
/// <c>IUniPlusBlindIndexService</c> (ADR-0121): cada categoria de dado tem a própria chave, e nenhuma é compartilhada
/// com outro módulo. Em produção (<c>Provider=vault</c>) as três chaves precisam existir no Transit engine antes da
/// implantação, trabalho de infraestrutura; em desenvolvimento e testes (<c>Provider=local</c>) qualquer nome funciona.
/// </summary>
public static class ConfiguracaoEncryptionKeys
{
    /// <summary>Cifra do CPF de quem pode assinar.</summary>
    [ChaveDoVault(UsoDaChaveDoVault.CifrarEDecifrar)]
    public const string IdentificadoresAesGcm = "uniplus-configuracao-identificadores-aesgcm";

    /// <summary>
    /// Índice cego do CPF: localiza o cadastro pelo CPF da conta autenticada e garante um só cadastro por CPF, sem
    /// decifrar a tabela.
    /// </summary>
    [ChaveDoVault(UsoDaChaveDoVault.CalcularHmac)]
    public const string IdentificadoresHmac = "uniplus-configuracao-identificadores-hmac";

    /// <summary>Cifra do e-mail e do telefone de quem pode assinar.</summary>
    [ChaveDoVault(UsoDaChaveDoVault.CifrarEDecifrar)]
    public const string ContatosAesGcm = "uniplus-configuracao-contatos-aesgcm";
}
