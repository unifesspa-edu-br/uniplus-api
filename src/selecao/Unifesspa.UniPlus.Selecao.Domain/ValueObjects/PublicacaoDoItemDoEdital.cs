namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Enums;

/// <summary>
/// Como um ato se liga a um item que o edital declara publicar: a publicação original do item, que abre um
/// ciclo, ou a correção de uma publicação, que não tem ciclo próprio.
/// </summary>
/// <remarks>
/// <para>
/// O ciclo é o número da vez em que o item é publicado: o primeiro resultado do item é o ciclo 1, e cada
/// retificação que exige novo resultado do mesmo item abre o ciclo seguinte. A publicação original de um ciclo
/// maior que 1 guarda a publicação original do ciclo anterior que ela substitui.
/// </para>
/// <para>
/// Aqui só se confere a coerência entre o ciclo e a publicação substituída. Que a substituída seja do mesmo
/// item e do ciclo anterior depende dos atos já registrados e é conferido pela aplicação. Quem constrói um valor
/// incoerente comete erro de programação: o ciclo vem da conferência, não do payload.
/// </para>
/// </remarks>
public sealed record PublicacaoDoItemDoEdital
{
    public const int PrimeiroCiclo = 1;

    private PublicacaoDoItemDoEdital(IdentidadeDoItemDoEdital item, int? ciclo, Guid? publicacaoSubstituidaId)
    {
        Item = item;
        Ciclo = ciclo;
        PublicacaoSubstituidaId = publicacaoSubstituidaId;
    }

    public IdentidadeDoItemDoEdital Item { get; }

    public ContextoDaPublicacao? Contexto { get; private init; }

    /// <summary>O ciclo que a publicação original abre; nulo na correção.</summary>
    public int? Ciclo { get; }

    /// <summary>A publicação original do ciclo anterior que esta substitui; presente se e somente se o ciclo é maior que 1.</summary>
    public Guid? PublicacaoSubstituidaId { get; }

    /// <summary>A publicação original do item no <paramref name="ciclo"/>; do ciclo 2 em diante, informa a que substitui.</summary>
    public static PublicacaoDoItemDoEdital Original(IdentidadeDoItemDoEdital item, int ciclo, Guid? publicacaoSubstituidaId = null, ContextoDaPublicacao? contexto = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentOutOfRangeException.ThrowIfLessThan(ciclo, PrimeiroCiclo);

        if (contexto is not null && item.Papel is not (PapelDaPublicacaoPrevista.Preliminar or PapelDaPublicacaoPrevista.Definitivo))
        {
            throw new ArgumentException("A publicação com contexto deve ter papel preliminar ou definitivo.", nameof(item));
        }

        ConferirPublicacaoSubstituida(ciclo, publicacaoSubstituidaId);

        return new(item, ciclo, publicacaoSubstituidaId) { Contexto = contexto };
    }

    private static void ConferirPublicacaoSubstituida(int ciclo, Guid? publicacaoSubstituidaId)
    {
        if (ciclo == PrimeiroCiclo && publicacaoSubstituidaId is not null)
        {
            throw new ArgumentException("A publicação do primeiro ciclo não substitui outra.", nameof(publicacaoSubstituidaId));
        }

        if (ciclo > PrimeiroCiclo && (publicacaoSubstituidaId is null || publicacaoSubstituidaId == Guid.Empty))
        {
            throw new ArgumentException("A publicação de um ciclo seguinte deve informar a publicação que substitui.", nameof(publicacaoSubstituidaId));
        }
    }

    /// <summary>A correção de uma publicação do item: segue a cadeia do ato corrigido e não tem ciclo próprio.</summary>
    public static PublicacaoDoItemDoEdital Correcao(IdentidadeDoItemDoEdital item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new(item, null, null);
    }
}
