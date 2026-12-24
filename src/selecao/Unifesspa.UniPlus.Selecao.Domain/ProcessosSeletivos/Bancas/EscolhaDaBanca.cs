namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Entre as bancas prontas que atendem a modalidade, a pessoa vai à que recebeu menos pessoas da chamada; no empate, à primeira na
/// ordem do edital. A banca que fica pronta depois das outras recebe as próximas pessoas até igualá-las.
/// </summary>
internal static class EscolhaDaBanca
{
    /// <param name="naOrdem">As bancas que atendem a modalidade do convocado, na ordem do edital.</param>
    /// <param name="prontas">As que já podem receber convocados.</param>
    /// <param name="recebidas">Quantas pessoas da chamada cada uma já recebeu; a que não consta não recebeu nenhuma.</param>
    /// <returns>A banca escolhida; nula quando nenhuma está pronta.</returns>
    internal static Guid? Escolher(IReadOnlyList<Guid> naOrdem, IReadOnlySet<Guid> prontas, IReadOnlyDictionary<Guid, int> recebidas) =>
        naOrdem.Where(prontas.Contains).Select(static banca => (Guid?)banca).MinBy(banca => recebidas.GetValueOrDefault(banca!.Value));
}
