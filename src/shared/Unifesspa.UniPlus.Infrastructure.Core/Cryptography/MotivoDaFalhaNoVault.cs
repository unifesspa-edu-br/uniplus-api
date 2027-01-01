namespace Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

using VaultSharp.Core;

/// <summary>
/// Motivos da falha no Vault, sem endereço, token nem mensagem do Vault: a consulta de saúde os
/// devolve e o registro das operações de cifra os mostra, para distinguir tempo esgotado de recusa.
/// </summary>
internal static class MotivoDaFalhaNoVault
{
    internal const string AusenteOuSemPermissao = "ausente ou sem permissão";
    internal const string NaoEncontrada = "não encontrada";
    internal const string SemRespostaNoPrazo = "sem resposta no prazo";
    internal const string SemConexao = "sem conexão com o Vault";
    internal const string RespostaInvalida = "resposta inválida";
    internal const string CredencialNaoLida = "credencial de acesso ao Vault não lida";

    private const int SemAutorizacao = 403;

    // Textos com que o Transit engine recusa a operação sobre uma chave que não existe.
    private static readonly string[] RecusasPorChaveInexistente =
        ["encryption key not found", "convergent encryption requires derivation"];

    internal static string Motivo(Exception falha) => falha switch
    {
        VaultApiException recusa => MotivoDaRecusa(recusa),
        HttpRequestException => SemConexao,
        OperationCanceledException or TimeoutException => SemRespostaNoPrazo,
        InvalidOperationException or IOException or UnauthorizedAccessException => CredencialNaoLida,
        _ => RespostaInvalida,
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
