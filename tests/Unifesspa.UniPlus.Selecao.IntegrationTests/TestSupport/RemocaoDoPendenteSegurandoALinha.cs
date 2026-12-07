namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

internal sealed class RemocaoDoPendenteSegurandoALinha : IAsyncDisposable
{
    private static readonly TimeSpan Prazo = TimeSpan.FromSeconds(30);
    private readonly UniPlusDbContext _context;
    private readonly TaskCompletionSource _linhaSegurada = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _liberar = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public RemocaoDoPendenteSegurandoALinha(ProcessoSeletivoDbFixture banco, Guid documentoId)
    {
        ArgumentNullException.ThrowIfNull(banco);
        _context = banco.CreateDbContext();
        Resultado = RemoverAsync(documentoId);
    }

    public Task<bool> Resultado { get; }

    private async Task<bool> RemoverAsync(Guid id)
    {
        await using IDbContextTransaction transacao = await _context.Database.BeginTransactionAsync();
        bool removido = await new DocumentoAPublicarRepository(_context)
            .RemoverSePendenteVencidoAsync(id, TimeProvider.System.GetUtcNow());
        _linhaSegurada.SetResult();
        await _liberar.Task;
        await transacao.CommitAsync();
        return removido;
    }

    public async Task AguardarLinhaSeguradaAsync()
    {
        await await Task.WhenAny(_linhaSegurada.Task, Resultado, Task.Delay(Prazo));
        _linhaSegurada.Task.IsCompleted.Should().BeTrue($"a remoção deve segurar a linha dentro de {Prazo}");
    }

    public void Liberar() => _liberar.TrySetResult();

    public async ValueTask DisposeAsync()
    {
        Liberar();
        await Task.WhenAny(Resultado);
        await _context.DisposeAsync();
    }
}
