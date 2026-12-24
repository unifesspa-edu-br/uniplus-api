namespace Unifesspa.UniPlus.Infrastructure.Core.Errors;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Traduz um <see cref="DomainError"/> isolado para os campos <c>status</c>/<c>type</c>/
/// <c>title</c>/<c>code</c> RFC 9457 (ADR-0023/ADR-0024) — o mesmo trio que
/// <c>IDomainErrorMapper</c> resolve, sem repetir a lógica de fallback ("código não
/// mapeado" → 400/<c>uniplus.erro_nao_mapeado</c>) em cada lugar que precisa dela.
/// </summary>
public static class DomainErrorProblemDetailsFactory
{
    public static (int Status, string Type, string Title, string Code, bool RetryableConflict) Resolve(
        DomainError error, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(mapper);

        // Erro não mapeado nunca é retentável: não se afirma sobre um código que o catálogo não
        // conhece, e a ausência do campo é o sinal de que o cliente não deve contar com a repetição.
        DomainErrorMapping resolvido = MapeamentoDe(error.Code, mapper);
        return (resolvido.Status, mapper.GetProblemTypeUri(resolvido.Code), resolvido.Title, resolvido.Code, resolvido.RetryableConflict);
    }

    /// <summary>O código público de um erro de domínio, para a resposta que o cita sem ser ela mesma a recusa.</summary>
    /// <param name="codigoDoErro">O código com que o domínio nomeia o erro.</param>
    /// <param name="mapper">O catálogo de erros da API.</param>
    public static string CodigoPublicoDe(string codigoDoErro, IDomainErrorMapper mapper)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoDoErro);
        ArgumentNullException.ThrowIfNull(mapper);
        return MapeamentoDe(codigoDoErro, mapper).Code;
    }

    private static DomainErrorMapping MapeamentoDe(string codigoDoErro, IDomainErrorMapper mapper) =>
        mapper.TryGetMapping(codigoDoErro, out DomainErrorMapping? mapping) ? mapping : ErrosDaFronteiraHttp.ErroDeDominioNaoMapeado;
}
