namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>A decisão sobre um documento, antes de cifrada.</summary>
/// <param name="ItemId">O documento decidido (<see cref="ItemDaAnalise.ItemId"/>).</param>
/// <param name="ComprovanteId">O comprovante do envio analisado.</param>
/// <param name="Conteudo">O que vai cifrado no registro da decisão.</param>
public sealed record DocumentoDecidido(Guid ItemId, Guid ComprovanteId, ConteudoDoItemDoParecer Conteudo)
{
    /// <summary>
    /// Se as duas decisões dizem o mesmo sobre o mesmo documento e o mesmo envio. O identificador do registro e a ordem em que os
    /// itens do edital foram citados não são conteúdo.
    /// </summary>
    public bool DecideOMesmoQue(DocumentoDecidido outro)
    {
        ArgumentNullException.ThrowIfNull(outro);
        return ItemId == outro.ItemId
            && ComprovanteId == outro.ComprovanteId
            && SemRegistroNemItensDoEdital(Conteudo) == SemRegistroNemItensDoEdital(outro.Conteudo)
            && EmOrdem(Conteudo.ItensDoEdital).SequenceEqual(EmOrdem(outro.Conteudo.ItensDoEdital), StringComparer.Ordinal);
    }

    public override string ToString() => nameof(DocumentoDecidido);

    private static ConteudoDoItemDoParecer SemRegistroNemItensDoEdital(ConteudoDoItemDoParecer conteudo) =>
        conteudo with { ItemDoParecerId = Guid.Empty, ItensDoEdital = Array.Empty<string>() };

    private static IOrderedEnumerable<string> EmOrdem(IReadOnlyList<string> itensDoEdital) => itensDoEdital.Order(StringComparer.Ordinal);
}
