namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>
/// Segura a resposta da consulta que confere se o nome da modalidade já existe, depois que o banco a respondeu, até que todas as
/// requisições simultâneas tenham feito essa consulta. Assim nenhuma grava antes de as outras terem conferido, e quem decide
/// a corrida é o índice único do banco. Só vale enquanto estiver armada; o prazo limite é apenas uma proteção contra travar o teste.
/// </summary>
internal sealed class BarreiraDaConsultaDeNomeDeModalidade : DbCommandInterceptor
{
    private static readonly TimeSpan PrazoLimite = TimeSpan.FromSeconds(15);

    private readonly int _participantes;
    private TaskCompletionSource _todosChegaram = NovaPorta();
    private int _chegadas;
    private int _armada;

    public BarreiraDaConsultaDeNomeDeModalidade(int participantes)
    {
        _participantes = participantes;
    }

    /// <summary>Quantas consultas de nome chegaram à barreira desde que foi armada.</summary>
    public int Chegadas => Volatile.Read(ref _chegadas);

    public void Armar()
    {
        Volatile.Write(ref _chegadas, 0);
        _todosChegaram = NovaPorta();
        Volatile.Write(ref _armada, 1);
    }

    public void Desarmar() => Volatile.Write(ref _armada, 0);

    public override async ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _armada) == 1 && ConfereNomeDaModalidade(command))
        {
            await EsperarAsOutrasAsync(cancellationToken);
        }

        return result;
    }

    private static TaskCompletionSource NovaPorta() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static bool ConfereNomeDaModalidade(DbCommand command) =>
        command.CommandText.Contains("EXISTS", StringComparison.OrdinalIgnoreCase)
        && command.CommandText.Contains("modalidades", StringComparison.Ordinal)
        && command.CommandText.Contains(".nome", StringComparison.Ordinal);

    private async Task EsperarAsOutrasAsync(CancellationToken cancellationToken)
    {
        TaskCompletionSource porta = _todosChegaram;
        if (Interlocked.Increment(ref _chegadas) >= _participantes)
        {
            porta.TrySetResult();
        }

        await porta.Task.WaitAsync(PrazoLimite, cancellationToken);
    }
}
