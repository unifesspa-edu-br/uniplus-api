namespace Unifesspa.UniPlus.Selecao.API.Http;

using Microsoft.Net.Http.Headers;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Decodifica o header <c>If-Match</c> no <b>boundary</b> (ADR-0031): o que atravessa para
/// dentro é o value object <see cref="PrecondicaoIfMatch"/>, nunca o texto cru.
/// </summary>
/// <remarks>
/// <para>
/// <b>O transporte valida só a sintaxe</b>; quem decide se a precondição <b>casa</b> com o ETag da
/// inscrição é o domínio, com o agregado carregado.
/// </para>
/// </remarks>
public static class IfMatchHeader
{
    /// <summary>
    /// <see cref="PrecondicaoIfMatch"/> correspondente ao header, ou <b>400</b>
    /// (<c>Precondicao.Malformada</c>) quando ele viola a gramática da RFC 9110 §13.1.1.
    /// </summary>
    /// <param name="valor">
    /// O header cru, como o model binder o entrega — <see langword="null"/> quando ausente.
    /// Múltiplos <c>If-Match</c> na mesma requisição chegam aqui já concatenados por vírgula,
    /// que é a mesma forma da lista (<c>1#entity-tag</c>): os dois casos caem no mesmo split.
    /// </param>
    public static Result<PrecondicaoIfMatch> Analisar(string? valor)
    {
        // A ausência é válida; o domínio decide a recusa 428 com o agregado carregado.
        if (valor is null)
        {
            return Result<PrecondicaoIfMatch>.Success(PrecondicaoIfMatch.Ausente);
        }

        string[] itens = valor.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return itens is ["*"]
            ? Result<PrecondicaoIfMatch>.Success(PrecondicaoIfMatch.Curinga)
            : LerAsVersoesInformadas(itens);
    }

    private static Result<PrecondicaoIfMatch> LerAsVersoesInformadas(string[] itens)
    {
        if (itens.Length == 0 || itens.Contains("*", StringComparer.Ordinal)
            || !EntityTagHeaderValue.TryParseList(itens, out IList<EntityTagHeaderValue>? tags) || tags is null)
        {
            return Result<PrecondicaoIfMatch>.Failure(new DomainError(
                "Precondicao.Malformada", "Recarregue a página e tente de novo."));
        }

        // Marcas fracas são válidas, mas não casam na comparação forte exigida pelo If-Match.
        List<string> fortes = [.. tags.Where(static t => !t.IsWeak).Select(static t => t.ToString())];
        return Result<PrecondicaoIfMatch>.Success(PrecondicaoIfMatch.DeTags(fortes));
    }
}
