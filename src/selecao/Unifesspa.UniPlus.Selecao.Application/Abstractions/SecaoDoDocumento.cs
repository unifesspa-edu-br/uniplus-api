namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Uma parte do documento, com título próprio e as tabelas na ordem em que aparecem.</summary>
public sealed record SecaoDoDocumento
{
    /// <exception cref="ArgumentException">O título está em branco.</exception>
    public SecaoDoDocumento(string titulo, IReadOnlyList<TabelaDoDocumento> tabelas)
    {
        DocumentoComTabelas.ExigirTextoVisivel(titulo, nameof(titulo));
        ArgumentNullException.ThrowIfNull(tabelas);

        Titulo = titulo;
        Tabelas = [.. tabelas];
    }

    public string Titulo { get; }

    public IReadOnlyList<TabelaDoDocumento> Tabelas { get; }

    public override string ToString() => $"{nameof(SecaoDoDocumento)} com {Tabelas.Count} tabela(s)";
}
