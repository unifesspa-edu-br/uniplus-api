namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using System.Text.Json;

/// <summary>
/// Grava os dados calculados que a apuração do enquadramento calculou e que a inscrição enviada ainda não tinha, como a
/// faixa etária que uma retificação passou a citar (ADR-0181). Quem grava é o primeiro ato bem-sucedido que efetiva uma
/// decisão com base na apuração, na mesma transação dele e sob a trava exclusiva do processo mantida desde a apuração.
/// </summary>
/// <remarks>
/// Cada inscrição disputa a revisão com quem a grava pelo agregado (ADR-0141): a revisão avança, e a inscrição que mudou
/// desde a leitura não recebe nada. A gravação não salva por conta própria; quem chama confirma a transação.
/// </remarks>
public interface IGravacaoDosDadosCalculadosDoEnquadramento
{
    /// <returns>As inscrições que mudaram desde a leitura, sem nada gravado: quem chama apura de novo.</returns>
    Task<IReadOnlyList<Guid>> GravarAsync(
        IReadOnlyList<DadoCalculadoAGravar> calculados, DateTimeOffset instante, CancellationToken cancellationToken = default);
}

/// <summary>
/// Um dado calculado pela apuração que a inscrição não gravou: o valor e a data de referência usada no cálculo. São dado
/// pessoal (idade, data): a representação em texto não os mostra (ADR-0181).
/// </summary>
/// <param name="RevisaoLida">A revisão da inscrição quando as respostas de que o cálculo saiu foram lidas.</param>
public sealed record DadoCalculadoAGravar(Guid InscricaoId, int RevisaoLida, string DadoCodigo, JsonElement Valor, DateOnly DataDeReferencia)
{
    public override string ToString() => $"{nameof(DadoCalculadoAGravar)} {{ {nameof(InscricaoId)} = {InscricaoId}, {nameof(DadoCodigo)} = {DadoCodigo} }}";
}
