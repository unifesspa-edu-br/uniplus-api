namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Application.Abstractions.Email;

public sealed class CatalogoDeFinalidadesDeEmail
{
    private readonly FrozenSet<string> _finalidades;

    public CatalogoDeFinalidadesDeEmail(IEnumerable<IFinalidadesDeEmailDoModulo> modulos)
    {
        ArgumentNullException.ThrowIfNull(modulos);
        HashSet<string> reunidas = new(StringComparer.Ordinal);
        foreach (IFinalidadesDeEmailDoModulo modulo in modulos)
        {
            AdicionarFinalidades(reunidas, modulo);
        }

        if (reunidas.Count == 0) throw new InvalidOperationException("O catálogo de finalidades de e-mail está vazio.");
        _finalidades = reunidas.ToFrozenSet(StringComparer.Ordinal);
    }

    public IReadOnlyCollection<string> Todas => _finalidades;

    public bool Reconhece(string? finalidade) => finalidade is not null && _finalidades.Contains(finalidade);

    private static void AdicionarFinalidades(HashSet<string> reunidas, IFinalidadesDeEmailDoModulo modulo)
    {
        HashSet<string> finalidadesDoModulo = new(StringComparer.Ordinal);
        foreach (string finalidade in modulo.Finalidades)
        {
            if (string.IsNullOrWhiteSpace(finalidade))
                throw new InvalidOperationException($"Finalidade de e-mail em branco no módulo {modulo.GetType().Name}.");
            finalidadesDoModulo.Add(finalidade);
        }

        foreach (string finalidade in finalidadesDoModulo)
        {
            if (!reunidas.Add(finalidade))
                throw new InvalidOperationException($"Finalidade de e-mail repetida no módulo {modulo.GetType().Name}.");
        }
    }
}
