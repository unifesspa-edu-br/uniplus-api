namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Quem assina o documento, na ordem da lista, e o local e a data que aparecem junto dos nomes.</summary>
/// <remarks>Traz nome de pessoa, por isso <see cref="ToString"/> informa só a quantidade.</remarks>
public sealed record AssinantesDoDocumento
{
    /// <exception cref="ArgumentException">Não há nome algum, ou o local e a data ou um dos nomes está em branco.</exception>
    public AssinantesDoDocumento(string localEData, IReadOnlyList<string> nomes)
    {
        DocumentoComTabelas.ExigirTextoVisivel(localEData, nameof(localEData));
        ArgumentNullException.ThrowIfNull(nomes);
        ArgumentOutOfRangeException.ThrowIfZero(nomes.Count, nameof(nomes));

        foreach (string nome in nomes)
        {
            DocumentoComTabelas.ExigirTextoVisivel(nome, nameof(nomes));
        }

        LocalEData = localEData;
        Nomes = [.. nomes];
    }

    public string LocalEData { get; }

    public IReadOnlyList<string> Nomes { get; }

    public override string ToString() => $"{nameof(AssinantesDoDocumento)} com {Nomes.Count} nome(s)";
}
