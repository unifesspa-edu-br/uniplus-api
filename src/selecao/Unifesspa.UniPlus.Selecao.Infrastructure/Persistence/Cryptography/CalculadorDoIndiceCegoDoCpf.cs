namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

using System.Collections.Concurrent;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Calcula o índice cego do CPF da Seleção, com a chave HMAC de identificadores do módulo. Quem grava
/// a inscrição e quem cruza arquivos externos com ela precisam produzir exatamente o mesmo valor,
/// senão o CPF nunca casa.
/// </summary>
public sealed class CalculadorDoIndiceCegoDoCpf : IIndiceCegoDoCpf
{
    private const int GrauDeParalelismo = 16;

    private readonly IUniPlusBlindIndexService _blindIndex;

    public CalculadorDoIndiceCegoDoCpf(IUniPlusBlindIndexService blindIndex)
    {
        ArgumentNullException.ThrowIfNull(blindIndex);

        _blindIndex = blindIndex;
    }

    /// <summary>Calcula o índice cego do CPF, informado como os onze dígitos.</summary>
    public Task<byte[]> ComputarAsync(string cpf, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cpf);

        return CalculoDoIndiceCegoDoCpf.ComputarAsync(
            _blindIndex, SelecaoEncryptionKeys.IdentificadoresHmac, cpf, cancellationToken);
    }

    /// <summary>
    /// Cada índice é uma chamada ao cofre de chaves, sem versão em lote: o paralelismo é limitado
    /// para não saturá-lo.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, IndiceCegoDoCpf>> CalcularAsync(
        IReadOnlyCollection<string> cpfs, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cpfs);

        ConcurrentDictionary<string, IndiceCegoDoCpf> indices = new(StringComparer.Ordinal);
        await Parallel.ForEachAsync(
            cpfs.Distinct(StringComparer.Ordinal),
            new ParallelOptions { MaxDegreeOfParallelism = GrauDeParalelismo, CancellationToken = cancellationToken },
            async (cpf, ct) => indices[cpf] = IndiceCegoDoCpf.De(await ComputarAsync(cpf, ct).ConfigureAwait(false)))
            .ConfigureAwait(false);

        return indices;
    }
}
