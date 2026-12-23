namespace Unifesspa.UniPlus.Infrastructure.Core.HealthChecks;

using Cryptography;

using Microsoft.Extensions.Diagnostics.HealthChecks;

/// <summary>
/// Acusa a chave do Vault que não responde à operação para a qual a API a usa.
/// </summary>
/// <remarks>
/// Degradado, nunca indisponível, e fora da verificação de prontidão: tirar a API do ar por causa de uma chave derrubaria
/// também o que não depende dela. O <c>HealthCheckService</c> registra a descrição em <c>Warning</c>, e é por ali que o
/// nome da chave chega a quem opera; a resposta pública traz só o estado.
/// </remarks>
internal sealed class ChavesDoVaultHealthCheck(VerificacaoDasChavesDoVault verificacao) : IHealthCheck
{
    internal const string Nome = "chaves-do-vault";

    /// <summary>
    /// Última proteção: cada chave já tem o próprio prazo, menor que este, e só a verificação que passar dele é
    /// interrompida.
    /// </summary>
    internal static readonly TimeSpan TempoLimite = TimeSpan.FromSeconds(3);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<ChaveDoVault, string> falhas =
            await verificacao.ObterFalhasAsync(cancellationToken).ConfigureAwait(false);

        return falhas.Count == 0
            ? HealthCheckResult.Healthy("Todas as chaves do Vault responderam.")
            : HealthCheckResult.Degraded($"Chaves do Vault que não responderam: {Descrever(falhas)}.");
    }

    private static string Descrever(IReadOnlyDictionary<ChaveDoVault, string> falhas) =>
        string.Join("; ", falhas
            .OrderBy(static falha => falha.Key.Nome, StringComparer.Ordinal)
            .Select(static falha => $"{falha.Key.Nome} ({DescreverUso(falha.Key.Uso)}): {falha.Value}"));

    private static string DescreverUso(UsoDaChaveDoVault uso) =>
        uso == UsoDaChaveDoVault.CalcularHmac ? "calcular HMAC" : "cifrar e decifrar";
}
