namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// O que se mostra de uma votação depois que ela decide: o placar e as observações dos votos que contaram, separadas por sentido.
/// O voto é sigiloso: as observações vão sem autoria e em ordem do próprio texto.
/// </summary>
/// <param name="Placar">O sentido apurado e a quantidade de votos em cada sentido.</param>
/// <param name="Forma">Como os votos chegaram ao sentido.</param>
/// <param name="Favoraveis">As observações dos votos favoráveis.</param>
/// <param name="Desfavoraveis">As observações dos votos desfavoráveis.</param>
public sealed record PlacarEObservacoes(
    ApuracaoDaVotacao Placar, FormaDoResultado Forma, IReadOnlyList<string> Favoraveis, IReadOnlyList<string> Desfavoraveis)
{
    /// <param name="placar">O placar da votação que decidiu.</param>
    /// <param name="forma">Como os votos chegaram ao sentido.</param>
    /// <param name="votos">O sentido e a observação de cada voto que contou.</param>
    public static PlacarEObservacoes De(
        ApuracaoDaVotacao placar, FormaDoResultado forma, IReadOnlyCollection<(SentidoDoMotivo Sentido, string Observacao)> votos)
    {
        ArgumentNullException.ThrowIfNull(placar);
        ArgumentNullException.ThrowIfNull(votos);
        return new(placar, forma, DoSentido(votos, SentidoDoMotivo.Favoravel), DoSentido(votos, SentidoDoMotivo.Desfavoravel));
    }

    public override string ToString() => nameof(PlacarEObservacoes);

    private static string[] DoSentido(
        IReadOnlyCollection<(SentidoDoMotivo Sentido, string Observacao)> votos, SentidoDoMotivo sentido) =>
        [.. votos.Where(voto => voto.Sentido == sentido).Select(static voto => voto.Observacao).Order(StringComparer.Ordinal)];
}
