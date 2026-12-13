namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As modalidades da convocação que uma banca atende. Sem declaração, a banca atende o público inteiro; declarado, só as
/// modalidades da lista; declarado e vazio, nenhuma.
/// </summary>
/// <param name="Declarado">Se a banca declarou o filtro, mesmo que vazio.</param>
/// <param name="Codigos">Os códigos declarados, sem repetição e em ordem; vazio quando não declarado.</param>
internal sealed record FiltroDeModalidades(bool Declarado, IReadOnlyList<string> Codigos)
{
    internal static FiltroDeModalidades Ausente { get; } = new(false, []);

    internal static FiltroDeModalidades De(bool declarado, IEnumerable<ModalidadeDaConvocacaoCopiada> modalidades)
    {
        ArgumentNullException.ThrowIfNull(modalidades);

        return new(declarado, [.. modalidades.Select(static modalidade => modalidade.Codigo).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)]);
    }

    internal bool Atende(string codigo) => !Declarado || Codigos.Contains(codigo, StringComparer.Ordinal);

    /// <summary>Se as duas bancas atendem exatamente o mesmo público, caso em que julgam em paralelo.</summary>
    internal bool MesmaCompetencia(FiltroDeModalidades outro)
    {
        ArgumentNullException.ThrowIfNull(outro);

        return Declarado == outro.Declarado && Codigos.SequenceEqual(outro.Codigos, StringComparer.Ordinal);
    }

    /// <summary>As modalidades declaradas que as duas bancas atendem; a banca sem declaração atende todas, e nada se sabe além da lista da outra.</summary>
    internal IReadOnlyList<string> EmComumCom(FiltroDeModalidades outro)
    {
        ArgumentNullException.ThrowIfNull(outro);

        return (Declarado, outro.Declarado) switch
        {
            (false, false) => [],
            (false, true) => outro.Codigos,
            (true, false) => Codigos,
            _ => [.. Codigos.Intersect(outro.Codigos, StringComparer.Ordinal)],
        };
    }
}
