namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As modalidades da convocação que uma banca atende, quando declaradas. Sem declaração, a competência é indeterminada.
/// </summary>
/// <param name="Declarado">Se a banca declarou o filtro, mesmo que vazio.</param>
/// <param name="Codigos">Os códigos declarados, sem repetição e em ordem; vazio quando não declarado.</param>
internal sealed record FiltroDeModalidades(bool Declarado, IReadOnlyList<string> Codigos)
{
    internal static FiltroDeModalidades Ausente { get; } = new(false, []);

    internal static FiltroDeModalidades De(bool declarado, IEnumerable<ModalidadeDaConvocacaoCopiada> modalidades)
    {
        ArgumentNullException.ThrowIfNull(modalidades);

        return new(declarado, [.. modalidades.Select(static modalidade => modalidade.Codigo).Distinct(StringComparer.Ordinal)]);
    }

    internal bool AlcancaInscricao(CodigosDeModalidadeDaInscricao modalidades) => !Declarado || modalidades.Todos.Any(Atende);

    internal bool Atende(string codigo) => Declarado && Codigos.Contains(codigo, StringComparer.Ordinal);

    /// <summary>
    /// Se as modalidades declaradas cobrem todas as que o processo oferta. Falso não quer dizer que a banca atende só algumas: sem
    /// modalidades declaradas o sistema não restringe quem ela atende, e sem modalidade ofertada não há o que cobrir.
    /// </summary>
    internal bool AtendeTodas(IReadOnlyList<string> oferecidas) => oferecidas.Count > 0 && oferecidas.All(Atende);

    /// <summary>Se a banca não deixa de fora nenhuma das modalidades dadas: sem filtro, ou com um filtro que alcança todas.</summary>
    internal bool NaoExclui(IReadOnlyList<string> codigos) => !Declarado || codigos.All(Atende);

    /// <summary>Se as duas bancas atendem exatamente o mesmo público, caso em que julgam em paralelo.</summary>
    internal bool MesmaCompetencia(FiltroDeModalidades outro)
    {
        ArgumentNullException.ThrowIfNull(outro);

        return Declarado && outro.Declarado && Codigos.Count == outro.Codigos.Count && Codigos.All(outro.Codigos.Contains);
    }

    /// <summary>As modalidades que as duas bancas comprovadamente atendem em comum.</summary>
    internal IReadOnlyList<string> EmComumCom(FiltroDeModalidades outro)
    {
        ArgumentNullException.ThrowIfNull(outro);

        return Declarado && outro.Declarado
            ? [.. Codigos.Intersect(outro.Codigos, StringComparer.Ordinal)]
            : [];
    }
}
