namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

/// <summary>As revisões acrescentadas ao PDF gerado, ou a recusa da primeira que tem problema.</summary>
public sealed record ResultadoDaLeituraDasRevisoes
{
    private ResultadoDaLeituraDasRevisoes(IReadOnlyList<RevisaoDoPdf> revisoes) => Revisoes = revisoes;

    public bool ForamLidas => Recusa is null;

    /// <summary>
    /// As lidas sem problema, na ordem em que foram acrescentadas. Quando há recusa, são as anteriores à recusada.
    /// </summary>
    public IReadOnlyList<RevisaoDoPdf> Revisoes { get; }

    public RecusaDaRevisao? Recusa { get; private init; }

    /// <summary>A posição da revisão recusada, a partir de 1. Nula quando não há recusa.</summary>
    public int? PosicaoDaRecusada => Recusa is null ? null : Revisoes.Count + 1;

    /// <summary>
    /// Só o nome do tipo da exceção que interrompeu a leitura, para o registro; nunca a mensagem nem trecho do arquivo.
    /// Nulo quando a leitura não foi interrompida.
    /// </summary>
    public string? TipoDaExcecao { get; private init; }

    /// <summary>
    /// As revisões lidas sem problema. Quando são mais que as assinaturas esperadas, a leitura parou nelas e o resto do
    /// arquivo não foi lido: quem chama precisa comparar as quantidades.
    /// </summary>
    public static ResultadoDaLeituraDasRevisoes Lidas(IReadOnlyCollection<RevisaoDoPdf> revisoes)
    {
        ArgumentNullException.ThrowIfNull(revisoes);

        return new ResultadoDaLeituraDasRevisoes([.. revisoes]);
    }

    /// <summary>A recusa da revisão seguinte às que foram lidas sem problema.</summary>
    public static ResultadoDaLeituraDasRevisoes Recusada(
        RecusaDaRevisao recusa, IReadOnlyCollection<RevisaoDoPdf> anteriores, string? tipoDaExcecao = null)
    {
        ArgumentNullException.ThrowIfNull(anteriores);

        return new ResultadoDaLeituraDasRevisoes([.. anteriores]) { Recusa = recusa, TipoDaExcecao = tipoDaExcecao };
    }
}
