namespace Unifesspa.UniPlus.Infrastructure.Core.Observability;

/// <summary>
/// Marca a chamada de saída que não pode virar registro de rastreamento: o corpo dela leva dado pessoal ou credencial,
/// e o rastreamento de chamadas de saída registra endereço, método e resultado da chamada.
/// </summary>
internal static class RequisicaoSemRastreamento
{
    private static readonly HttpRequestOptionsKey<bool> Chave = new("uniplus.sem_rastreamento");

    internal static void Marcar(HttpRequestMessage requisicao)
    {
        ArgumentNullException.ThrowIfNull(requisicao);
        requisicao.Options.Set(Chave, true);
    }

    /// <summary>Filtro do rastreamento das chamadas de saída: só as chamadas não marcadas são rastreadas.</summary>
    internal static bool DevePermitirRastreamento(HttpRequestMessage requisicao)
    {
        ArgumentNullException.ThrowIfNull(requisicao);
        return !(requisicao.Options.TryGetValue(Chave, out bool semRastreamento) && semRastreamento);
    }
}
