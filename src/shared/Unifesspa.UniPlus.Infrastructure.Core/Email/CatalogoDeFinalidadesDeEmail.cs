namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Application.Abstractions.Email;

public sealed class CatalogoDeFinalidadesDeEmail
{
    private readonly FrozenSet<string> _finalidades;
    private readonly FrozenDictionary<string, TimeSpan> _prazosCurtos;

    public CatalogoDeFinalidadesDeEmail(IEnumerable<IFinalidadesDeEmailDoModulo> modulos)
    {
        ArgumentNullException.ThrowIfNull(modulos);
        HashSet<string> reunidas = new(StringComparer.Ordinal);
        Dictionary<string, TimeSpan> curtos = new(StringComparer.Ordinal);
        foreach (IFinalidadesDeEmailDoModulo modulo in modulos)
        {
            AdicionarFinalidades(reunidas, modulo);
            AdicionarPrazosCurtos(curtos, modulo);
        }

        if (reunidas.Count == 0) throw new InvalidOperationException("O catálogo de finalidades de e-mail está vazio.");
        _finalidades = reunidas.ToFrozenSet(StringComparer.Ordinal);
        _prazosCurtos = curtos.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public IReadOnlyCollection<string> Todas => _finalidades;

    public bool Reconhece(string? finalidade) => finalidade is not null && _finalidades.Contains(finalidade);

    /// <summary>O prazo para o envio começar, quando a finalidade tem prazo próprio.</summary>
    public TimeSpan? PrazoCurtoDe(string finalidade) =>
        _prazosCurtos.TryGetValue(finalidade, out TimeSpan prazo) ? prazo : null;

    private static void AdicionarPrazosCurtos(Dictionary<string, TimeSpan> curtos, IFinalidadesDeEmailDoModulo modulo)
    {
        foreach ((string finalidade, TimeSpan prazo) in modulo.PrazosCurtos)
        {
            if (prazo <= TimeSpan.Zero || !modulo.Finalidades.Contains(finalidade, StringComparer.Ordinal))
                throw new InvalidOperationException($"Prazo curto de e-mail inválido no módulo {modulo.GetType().Name}.");

            curtos.Add(finalidade, prazo);
        }
    }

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
