namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Troca de uma coleção, aplicada pela raiz a uma lista com vínculo das partes ao processo.</summary>
internal readonly struct Troca<T>
    where T : class, IParteDoProcesso
{
    private readonly HashSet<T>? _saem;
    private readonly List<T>? _entram;

    internal Troca(IEnumerable<T> saem, IEnumerable<T> entram)
    {
        _saem = new HashSet<T>(saem, ReferenceEqualityComparer.Instance);
        _entram = [.. entram];
    }

    internal IReadOnlySet<T> Saem => _saem ?? new HashSet<T>();

    /// <summary>Na ordem em que chegam à coleção.</summary>
    internal IReadOnlyList<T> Entram => _entram ?? [];

    internal void AplicarEm(List<T> lista, Guid processoId)
    {
        lista.RemoveAll(Saem.Contains);
        foreach (T parte in Entram)
        {
            parte.VincularProcesso(processoId);
            lista.Add(parte);
        }
    }
}

internal static class Troca
{
    internal static Troca<T> Substituindo<T>(IEnumerable<T> saem, IEnumerable<T> entram)
        where T : class, IParteDoProcesso =>
        new(saem, entram);

    internal static Troca<T> Retirando<T>(IEnumerable<T> saem)
        where T : class, IParteDoProcesso =>
        new(saem, []);

    internal static Troca<T> Reunindo<T>(IReadOnlyCollection<Troca<T>> trocas)
        where T : class, IParteDoProcesso =>
        new(trocas.SelectMany(static t => t.Saem), trocas.SelectMany(static t => t.Entram));

    internal static Troca<T> Acrescentando<T>(IEnumerable<T> entram)
        where T : class, IParteDoProcesso =>
        new([], entram);
}
