namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A definição única de fase concluída, usada pelo início das fases e pela retificação. A fase que não começou não conclui.
/// A fase que declara resultado definitivo conclui quando todos os definitivos próprios foram publicados, no instante do
/// último; o definitivo publicado antes de a fase começar a conclui quando ela começa, nunca antes. A que não declara
/// conclui quando o período dela termina: o instante do fim ainda pertence ao período, de modo que ela conclui no primeiro
/// instante depois dele, e nunca antes de ter começado. O fim que a versão publicada declara vale, inclusive o prorrogado;
/// sem fim, o período não conclui a fase.
/// </summary>
internal static class ConclusaoDaFase
{
    /// <summary>
    /// O instante em que a fase passou a estar concluída, ou nulo quando ainda não está.
    /// </summary>
    /// <param name="inicio">O instante em que a fase começou, ou nulo quando não começou.</param>
    /// <param name="periodo">O período que a versão publicada declara para a fase.</param>
    /// <param name="publicacoesDosDefinitivos">
    /// Uma entrada por resultado definitivo próprio da fase, com o instante da publicação ou nulo se ainda não saiu. Lista
    /// vazia é a fase que não declara definitivo.
    /// </param>
    internal static DateTimeOffset? Instante(DateTimeOffset? inicio, JanelaDeTempo periodo, IReadOnlyList<DateTimeOffset?> publicacoesDosDefinitivos)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(publicacoesDosDefinitivos);

        if (inicio is not { } comecou)
        {
            return null;
        }

        return publicacoesDosDefinitivos.Count > 0
            ? DoUltimoDefinitivo(comecou, publicacoesDosDefinitivos)
            : DoFimDoPeriodo(comecou, periodo);
    }

    private static DateTimeOffset? DoUltimoDefinitivo(DateTimeOffset inicio, IReadOnlyList<DateTimeOffset?> publicacoes) =>
        publicacoes.Contains(null) ? null : publicacoes.Append(inicio).Max();

    private static DateTimeOffset? DoFimDoPeriodo(DateTimeOffset inicio, JanelaDeTempo periodo)
    {
        if (periodo.Fim is not { } fim)
        {
            return null;
        }

        DateTimeOffset primeiroInstanteDepoisDoFim = fim.AddTicks(1);

        return primeiroInstanteDepoisDoFim > inicio ? primeiroInstanteDepoisDoFim : inicio;
    }
}
