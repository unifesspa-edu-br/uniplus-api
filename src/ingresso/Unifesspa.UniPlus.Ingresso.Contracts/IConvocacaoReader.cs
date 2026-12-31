namespace Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>
/// Leitura das convocações pelos outros módulos. As excluídas, e as de chamada excluída, não aparecem. O leitor não confere
/// acesso nem registra consulta: quem chama autoriza antes de ler.
/// </summary>
public interface IConvocacaoReader
{
    /// <summary>As convocações identificadas, exceto as excluídas ou de chamadas excluídas.</summary>
    Task<IReadOnlyList<ConvocacaoView>> PorIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// As convocações de uma inscrição, da chamada publicada há mais tempo à mais recente. As de chamada cuja
    /// publicação ainda não chegou não aparecem.
    /// </summary>
    Task<IReadOnlyList<ConvocacaoView>> DaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken);

    /// <summary>As convocações das inscrições informadas, com os mesmos dados, exclusões e ordem de publicação da leitura de uma inscrição.</summary>
    Task<IReadOnlyList<ConvocacaoView>> DasInscricoesAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken);

    /// <summary>
    /// Todas as convocações de uma chamada, sem paginação e sem ordem definida: quem precisa de ordem ordena. Chamada que
    /// não existe ou foi excluída não tem convocação; a de publicação futura tem.
    /// </summary>
    Task<IReadOnlyList<ConvocacaoView>> DaChamadaAsync(Guid chamadaId, CancellationToken cancellationToken);

    /// <summary>
    /// Todas as convocações de várias chamadas numa só leitura, como em <see cref="DaChamadaAsync"/>: sem paginação e sem ordem
    /// definida.
    /// </summary>
    Task<IReadOnlyList<ConvocacaoView>> DasChamadasAsync(IReadOnlyCollection<Guid> chamadaIds, CancellationToken cancellationToken);

    /// <summary>A oferta de curso do grupo de origem de cada convocação pedida, pela convocação. As excluídas não aparecem.</summary>
    Task<IReadOnlyDictionary<Guid, Guid>> OfertasDeCursoAsync(IReadOnlyCollection<Guid> convocacaoIds, CancellationToken cancellationToken);
}
