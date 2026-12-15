namespace Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

using System.Text;

/// <summary>
/// Único ponto que sabe como um CPF normalizado (os onze dígitos) vira índice cego: HMAC do texto
/// <c>cpf:</c> seguido dos onze dígitos, com a chave HMAC informada por quem chama (uma por módulo,
/// ADR-0121). Quem grava e quem cruza dados com o índice precisam produzir exatamente o mesmo valor.
/// </summary>
public static class CalculoDoIndiceCegoDoCpf
{
    private const string Prefixo = "cpf:";

    public static Task<byte[]> ComputarAsync(
        IUniPlusBlindIndexService blindIndex, string nomeDaChave, string cpf, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(blindIndex);
        ArgumentException.ThrowIfNullOrEmpty(nomeDaChave);
        ArgumentNullException.ThrowIfNull(cpf);

        return blindIndex.ComputarAsync(nomeDaChave, Encoding.UTF8.GetBytes(Prefixo + cpf), cancellationToken);
    }
}
