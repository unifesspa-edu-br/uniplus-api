namespace Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

using System.Text.Json;

using Microsoft.Extensions.Options;

using VaultSharp;
using VaultSharp.Core;
using VaultSharp.V1.Commons;
using VaultSharp.V1.SecretsEngines.Transit;

/// <summary>
/// Executa no Vault a operação para a qual cada chave é usada, com um valor fixo sem dado pessoal, para saber se a chave
/// responde. Não grava nada e não cria a chave que falta.
/// </summary>
/// <param name="options">Endereço, credencial e mount do Vault.</param>
/// <param name="tempoLimite">Tempo limite de cada chamada; sem ele, vale o da verificação.</param>
internal sealed class ConsultaDasChavesNoVault(IOptions<EncryptionOptions> options, TimeSpan? tempoLimite = null)
    : VaultConnectedCryptographyServiceBase(options.Value, tempoLimite ?? TempoLimiteDaChamada)
{
    internal const string AusenteOuSemPermissao = "ausente ou sem permissão";
    internal const string NaoEncontrada = "não encontrada";
    internal const string SemRespostaNoPrazo = "sem resposta no prazo";
    internal const string SemConexao = "sem conexão com o Vault";
    internal const string RespostaInvalida = "resposta inválida";
    internal const string CredencialNaoLida = "credencial de acesso ao Vault não lida";

    private const int SemAutorizacao = 403;

    private static readonly TimeSpan TempoLimiteDaChamada = TimeSpan.FromSeconds(2);
    private static readonly string ValorFixo = Convert.ToBase64String("verificacao-das-chaves-do-vault"u8);

    // Textos com que o Transit engine recusa a operação sobre uma chave que não existe.
    private static readonly string[] RecusasPorChaveInexistente =
        ["encryption key not found", "convergent encryption requires derivation"];

    private readonly EncryptionOptions _options = options.Value;

    /// <summary>Usa a chave e diz se ela respondeu.</summary>
    /// <returns>
    /// <see langword="null"/> quando a chave respondeu; senão, o motivo da falha, sem endereço nem mensagem do Vault.
    /// </returns>
    public async Task<string?> ConsultarAsync(ChaveDoVault chave)
    {
        ArgumentNullException.ThrowIfNull(chave);

        try
        {
            return await ExecuteWithAuthRetryAsync(vault => UsarAsync(vault, chave), static () => { }).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is VaultApiException or HttpRequestException or OperationCanceledException
            or TimeoutException or InvalidOperationException or IOException or UnauthorizedAccessException or JsonException)
        {
            return MotivoDaFalha(ex);
        }
    }

    private Task<string?> UsarAsync(VaultClient vault, ChaveDoVault chave) =>
        chave.Uso == UsoDaChaveDoVault.CalcularHmac
            ? CalcularHmacAsync(vault, chave.Nome)
            : CifrarEDecifrarAsync(vault, chave.Nome);

    private async Task<string?> CifrarEDecifrarAsync(VaultClient vault, string nome)
    {
        // O Vault cria a chave ausente quando o token pode criar. Pedir cifra convergente sem contexto faz o Vault
        // recusar a criação; na chave que já existe, o parâmetro não tem efeito.
        EncryptRequestOptions pedido = new() { Base64EncodedPlainText = ValorFixo, ConvergentEncryption = true };
        Secret<EncryptionResponse> cifrado = await vault.V1.Secrets.Transit
            .EncryptAsync(nome, pedido, _options.VaultTransitMount).ConfigureAwait(false);

        // Resposta sem os dados esperados é falha da chave, e não exceção que esconda o nome dela no registro.
        return cifrado.Data?.CipherText is { Length: > 0 } textoCifrado
            ? await DecifrarEConferirAsync(vault, nome, textoCifrado).ConfigureAwait(false)
            : RespostaInvalida;
    }

    private async Task<string?> DecifrarEConferirAsync(VaultClient vault, string nome, string textoCifrado)
    {
        DecryptRequestOptions volta = new() { CipherText = textoCifrado };
        Secret<DecryptionResponse> decifrado = await vault.V1.Secrets.Transit
            .DecryptAsync(nome, volta, _options.VaultTransitMount).ConfigureAwait(false);

        return string.Equals(decifrado.Data?.Base64EncodedPlainText, ValorFixo, StringComparison.Ordinal) ? null : RespostaInvalida;
    }

    private async Task<string?> CalcularHmacAsync(VaultClient vault, string nome)
    {
        HmacRequestOptions pedido = new()
        {
            Base64EncodedInput = ValorFixo,
            KeyVersion = _options.ResolveBlindIndexKeyVersion(nome),
        };
        Secret<HmacResponse> resposta = await vault.V1.Secrets.Transit
            .GenerateHmacAsync(nome, pedido, _options.VaultTransitMount).ConfigureAwait(false);

        return string.IsNullOrEmpty(resposta.Data?.Hmac) ? RespostaInvalida : null;
    }

    private static string MotivoDaFalha(Exception falha) => falha switch
    {
        VaultApiException recusa => MotivoDaRecusa(recusa),
        HttpRequestException => SemConexao,
        OperationCanceledException or TimeoutException => SemRespostaNoPrazo,
        JsonException => RespostaInvalida,
        _ => CredencialNaoLida,
    };

    // Com a política da API, que só permite usar as chaves, o Vault responde 403 tanto para a chave que não existe quanto
    // para a chave sem permissão.
    private static string MotivoDaRecusa(VaultApiException recusa)
    {
        if (recusa.StatusCode == SemAutorizacao)
        {
            return AusenteOuSemPermissao;
        }

        return ChaveInexistente(recusa) ? NaoEncontrada : $"falha HTTP {recusa.StatusCode}";
    }

    private static bool ChaveInexistente(VaultApiException recusa) =>
        recusa.ApiErrors?.Any(static erro => RecusasPorChaveInexistente.Any(
            texto => erro.Contains(texto, StringComparison.OrdinalIgnoreCase))) == true;
}
