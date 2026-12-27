namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

using System.Collections.Immutable;

/// <summary>
/// Cada posição da lista da fase como valeu numa emissão, na ordem da lista, com ao menos uma pessoa que assina.
/// É uma cópia: mudar o cadastro depois não a altera.
/// </summary>
public sealed record AssinantesDaEmissao
{
    private AssinantesDaEmissao(ImmutableArray<PosicaoDoAssinante> posicoes, ImmutableArray<AssinanteApto> aptos) =>
        (Posicoes, Aptos) = (posicoes, aptos);

    /// <summary>Todas as posições da lista, inclusive as de quem ficou de fora.</summary>
    public IReadOnlyList<PosicaoDoAssinante> Posicoes { get; }

    /// <summary>Quem assina, na ordem da lista e com a posição que tem nela.</summary>
    public IReadOnlyList<AssinanteApto> Aptos { get; }

    public override string ToString() => nameof(AssinantesDaEmissao);

    /// <summary>Os nomes de quem assina, como vão no campo «assinante» do ato.</summary>
    /// <param name="aptos">Quem assina, na ordem da lista.</param>
    public static string NomesNoAto(IEnumerable<AssinanteApto> aptos)
    {
        ArgumentNullException.ThrowIfNull(aptos);
        return string.Join("; ", aptos.Select(static apto => apto.Nome));
    }

    /// <exception cref="ArgumentException">Ninguém pode assinar, ou as posições não vão de 1 em diante, na ordem.</exception>
    public static AssinantesDaEmissao Criar(IEnumerable<PosicaoDoAssinante> posicoes)
    {
        ArgumentNullException.ThrowIfNull(posicoes);
        ImmutableArray<PosicaoDoAssinante> todas = [.. posicoes];
        ImmutableArray<AssinanteApto> aptos = [.. todas.OfType<AssinanteApto>()];
        if (aptos.IsEmpty)
            throw new ArgumentException("A emissão precisa de ao menos uma pessoa que possa assinar.", nameof(posicoes));
        if (!todas.Select(static posicao => posicao.Posicao).SequenceEqual(Enumerable.Range(1, todas.Length)))
            throw new ArgumentException("As posições precisam ir de 1 em diante, na ordem da lista.", nameof(posicoes));
        return new(todas, aptos);
    }
}
