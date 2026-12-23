namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

/// <summary>As revisões acrescentadas ao PDF gerado, ou a recusa da primeira que tem problema.</summary>
public sealed record ResultadoDaLeituraDasRevisoes
{
    private ResultadoDaLeituraDasRevisoes(IReadOnlyList<RevisaoDoPdf> revisoes) => Revisoes = revisoes;

    public bool ForamLidas => Recusa is null;

    /// <summary>Na ordem em que foram acrescentadas. Vazia quando houve recusa ou quando nada foi acrescentado.</summary>
    public IReadOnlyList<RevisaoDoPdf> Revisoes { get; }

    public RecusaDaRevisao? Recusa { get; private init; }

    /// <summary>A posição da revisão recusada, a partir de 1. Nula quando não há recusa.</summary>
    public int? PosicaoDaRecusada { get; private init; }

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

    /// <exception cref="ArgumentOutOfRangeException">Quando a posição é menor que 1.</exception>
    public static ResultadoDaLeituraDasRevisoes Recusada(RecusaDaRevisao recusa, int posicao, string? tipoDaExcecao = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(posicao, 1);

        return new ResultadoDaLeituraDasRevisoes([]) { Recusa = recusa, PosicaoDaRecusada = posicao, TipoDaExcecao = tipoDaExcecao };
    }
}
