namespace Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Relógio do sistema que executa uma ação, uma única vez, na próxima consulta da hora. Serve para provar o que outro pedido
/// encontra quando chega exatamente no meio de uma operação que consulta o relógio, sem depender de threads nem de espera.
/// </summary>
internal sealed class RelogioComAcaoNaConsulta : TimeProvider
{
    private Action? _acao;

    public void NaProximaConsulta(Action acao) => _acao = acao;

    public override DateTimeOffset GetUtcNow()
    {
        Interlocked.Exchange(ref _acao, null)?.Invoke();
        return base.GetUtcNow();
    }
}
