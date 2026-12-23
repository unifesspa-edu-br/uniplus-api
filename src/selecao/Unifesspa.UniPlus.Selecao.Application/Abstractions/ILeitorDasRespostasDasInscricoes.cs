namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê das inscrições enviadas só as respostas de que dependem os dados citados por uma regra: as dos dados e dos subitens
/// pedidos, informadas ou calculadas pelo sistema, com a data de referência de cada dado calculado. Decifra só essas, sem
/// arquivo, sem documento e sem consulta externa (ADR-0121, ADR-0153). Não autoriza: quem chama já decidiu a permissão
/// antes de qualquer leitura (ADR-0078).
/// </summary>
public interface ILeitorDasRespostasDasInscricoes
{
    /// <returns>Uma leitura por inscrição pedida que existe, na ordem dos identificadores.</returns>
    Task<IReadOnlyList<RespostasLidas>> LerAsync(
        IReadOnlyCollection<Guid> inscricaoIds, RespostasPedidas pedidas, CancellationToken cancellationToken = default);

    /// <summary>
    /// As respostas pedidas, só dos envios informados em cada pedido. A mesma inscrição pode estar em mais de um pedido, com envios diferentes.
    /// </summary>
    /// <returns>As respostas de cada pedido cuja inscrição existe, pela chave dele.</returns>
    Task<IReadOnlyDictionary<Guid, RespostasLidas>> LerDosEnviosAsync(
        IReadOnlyCollection<RespostasDeEnvios> envios, RespostasPedidas pedidas, CancellationToken cancellationToken);
}

/// <summary>De que envios de uma inscrição ler as respostas.</summary>
/// <param name="Chave">Identifica o pedido no resultado.</param>
/// <param name="InscricaoId">A inscrição dos envios.</param>
/// <param name="PreenchimentoIds">Os formulários enviados cujas respostas se leem.</param>
public sealed record RespostasDeEnvios(Guid Chave, Guid InscricaoId, IReadOnlySet<Guid> PreenchimentoIds);

/// <summary>
/// O que ler de cada inscrição: os dados do candidato, pelo código, e, de cada grupo pedido, todas as ocorrências com só os
/// subitens pedidos dele.
/// </summary>
public sealed record RespostasPedidas(IReadOnlySet<string> Dados, IReadOnlyDictionary<string, IReadOnlySet<string>> SubitensPorGrupo)
{
    /// <summary>Tudo o que os pedidos leem, para uma leitura só: a união dos dados e, de cada grupo, a dos subitens.</summary>
    internal static RespostasPedidas Unir(IEnumerable<RespostasPedidas> pedidos)
    {
        RespostasPedidas[] todos = [.. pedidos];
        return new(todos.SelectMany(static pedido => pedido.Dados).ToHashSet(StringComparer.Ordinal),
            todos.SelectMany(static pedido => pedido.SubitensPorGrupo).GroupBy(static grupo => grupo.Key, static grupo => grupo.Value, StringComparer.Ordinal)
                .ToDictionary(static grupo => grupo.Key, static grupo => (IReadOnlySet<string>)grupo.SelectMany(static subitens => subitens).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal));
    }
}

/// <summary>
/// A revisão em que a inscrição foi lida e o formulário dela só com as respostas pedidas; as demais não foram lidas e
/// não aparecem nele.
/// </summary>
public sealed record RespostasLidas(Guid InscricaoId, int Revisao, FormularioDaInscricao Formulario);
