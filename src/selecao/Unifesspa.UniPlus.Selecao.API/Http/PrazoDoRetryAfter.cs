namespace Unifesspa.UniPlus.Selecao.API.Http;

/// <summary>O prazo do cabeçalho <c>Retry-After</c>, calculado num lugar só para as rotas que o emitem.</summary>
internal static class PrazoDoRetryAfter
{
    // O prazo sobe para o segundo inteiro seguinte: a pessoa que espera o valor informado já encontra o período vencido.
    internal static long Segundos(TimeSpan tempoRestante) => Math.Max(1, (long)Math.Ceiling(tempoRestante.TotalSeconds));
}
