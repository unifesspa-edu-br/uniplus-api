namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using System.Text.Json;

/// <summary>
/// Grava os dados calculados que a resolução dos dados citados calculou e que a inscrição enviada ainda não tinha, como a
/// faixa etária que uma retificação passou a citar (ADR-0181). Quem grava é o primeiro ato bem-sucedido que efetiva uma
/// decisão com base neles, na mesma transação dele e com as travas mantidas desde a leitura: a exclusiva do processo, ou a
/// compartilhada dele com a exclusiva do cálculo da classificação.
/// </summary>
/// <remarks>
/// A inscrição disputa a revisão com quem a grava pelo agregado (ADR-0141). São três passos, nesta ordem: preparar, salvar, que é
/// de quem chama, e avançar as revisões. O avanço vem por último porque retém as inscrições até o fim da transação.
/// </remarks>
public interface IGravacaoDosDadosCalculados
{
    /// <summary>
    /// Acrescenta ao contexto as respostas que faltam e o histórico delas, sem salvar e sem reter as inscrições. A resposta que já
    /// existe prevalece.
    /// </summary>
    /// <returns>As inscrições que recebem alguma resposta, cada uma com a revisão em que foi lida.</returns>
    Task<IReadOnlyDictionary<Guid, int>> PrepararAsync(
        IReadOnlyList<DadoCalculadoAGravar> calculados, DateTimeOffset instante, CancellationToken cancellationToken = default);

    /// <summary>Avança a revisão das inscrições que receberam resposta, depois de salvas as respostas.</summary>
    /// <returns>
    /// Falso quando alguma inscrição mudou desde a leitura ou foi cancelada. As respostas já estão na transação: quem chama precisa
    /// desfazê-la por inteiro.
    /// </returns>
    Task<bool> TentarAvancarRevisoesAsync(IReadOnlyDictionary<Guid, int> revisoesLidas, CancellationToken cancellationToken = default);
}

/// <summary>
/// Um dado calculado depois do envio que a inscrição não gravou: o valor e a data de referência usada no cálculo. São dado
/// pessoal (idade, data): a representação em texto não os mostra (ADR-0181).
/// </summary>
/// <param name="RevisaoLida">A revisão da inscrição quando as respostas de que o cálculo saiu foram lidas.</param>
public sealed record DadoCalculadoAGravar(Guid InscricaoId, int RevisaoLida, string DadoCodigo, JsonElement Valor, DateOnly DataDeReferencia)
{
    public override string ToString() => $"{nameof(DadoCalculadoAGravar)} {{ {nameof(InscricaoId)} = {InscricaoId}, {nameof(DadoCodigo)} = {DadoCodigo} }}";
}
