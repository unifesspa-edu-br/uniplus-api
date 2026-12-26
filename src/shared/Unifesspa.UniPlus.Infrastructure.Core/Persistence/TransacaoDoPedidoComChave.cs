namespace Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using System.Data.Common;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;

using Wolverine.Runtime;

/// <summary>Transação e mensagens cuja confirmação pertence ao responsável pelo pedido.</summary>
public sealed class TransacaoDoPedidoComChave : IConfirmacaoDoPedido
{
    private readonly List<Func<CancellationToken, Task>> _acoes = [];
    private readonly List<Func<CancellationToken, Task>> _acoesDaRecusa = [];

    public TransacaoDoPedidoComChave(DbConnection conexao, DbTransaction transacao, IWolverineRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(conexao);
        ArgumentNullException.ThrowIfNull(transacao);
        ArgumentNullException.ThrowIfNull(runtime);
        Conexao = conexao;
        Transacao = transacao;
        Guardiao = new MessageContext(runtime);
    }

    public static TransacaoDoPedidoComChave? Atual => AmbienteDoPedido.Atual as TransacaoDoPedidoComChave;
    public bool DeveGravarMesmoNaRecusa { get; private set; }
    public void GravarMesmoNaRecusa() => DeveGravarMesmoNaRecusa = true;

    public DbConnection Conexao { get; }
    public DbTransaction Transacao { get; }
    public MessageContext Guardiao { get; }

    public IDisposable Ativar() => AmbienteDoPedido.Ativar(this);

    public void AposConfirmar(Func<CancellationToken, Task> acao)
    {
        ArgumentNullException.ThrowIfNull(acao);
        _acoes.Add(acao);
    }

    public IReadOnlyList<Func<CancellationToken, Task>> AcoesAposConfirmar => _acoes;

    public void AposDesfazer(Func<CancellationToken, Task> acao)
    {
        ArgumentNullException.ThrowIfNull(acao);
        _acoesDaRecusa.Add(acao);
    }

    public IReadOnlyList<Func<CancellationToken, Task>> AcoesAposDesfazer => _acoesDaRecusa;

    public Task ConfirmarSemEnviarAsync(CancellationToken cancellationToken = default) => Transacao.CommitAsync(cancellationToken);

    public Task EnviarAsync() => Guardiao.FlushOutgoingMessagesAsync();

    public async Task DesfazerAsync(CancellationToken cancellationToken = default)
    {
        await Transacao.RollbackAsync(cancellationToken).ConfigureAwait(false);
        await Guardiao.ClearAllAsync().ConfigureAwait(false);
    }

}
