namespace Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;

using System.Globalization;

using Microsoft.Extensions.Logging;

using Npgsql;

/// <summary>
/// Aplica scripts SQL em ordem, cada um numa transação própria: o script que falha desfaz só a si mesmo e os anteriores
/// permanecem confirmados. Repetir a aplicação é responsabilidade do script, que deve ser idempotente.
/// </summary>
/// <remarks>
/// Cada espera por uma tabela em uso tem prazo. Esgotado o prazo, ou num impasse, o script inteiro é desfeito e tentado de novo,
/// porque o Job que prepara o banco não repete a execução.
/// </remarks>
internal sealed partial class ExecutorDeScriptsSql(string cadeiaDeConexao, EsperaNaPreparacaoDoBancoOptions espera, ILogger logger)
{
    internal const int Tentativas = 5;

    internal static readonly TimeSpan Pausa = TimeSpan.FromSeconds(2);

    public async Task ExecutarAsync(IReadOnlyList<ScriptSql> scripts, CancellationToken cancellationToken)
    {
        if (scripts.Count == 0)
        {
            return;
        }

        NpgsqlConnection conexao = new(cadeiaDeConexao);
        await using (conexao.ConfigureAwait(false))
        {
            await conexao.OpenAsync(cancellationToken).ConfigureAwait(false);
            foreach (ScriptSql script in scripts)
            {
                await AplicarAsync(conexao, script, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task AplicarAsync(NpgsqlConnection conexao, ScriptSql script, CancellationToken cancellationToken)
    {
        void AoReceberAviso(object? _, NpgsqlNoticeEventArgs recebido) => RegistrarAviso(script, recebido.Notice);

        conexao.Notice += AoReceberAviso;
        try
        {
            await AplicarComTentativasAsync(conexao, script, cancellationToken).ConfigureAwait(false);
        }
        catch (NpgsqlException excecao)
        {
            throw new InvalidOperationException($"Falha ao aplicar o script SQL '{script.Nome}'.", excecao);
        }

        conexao.Notice -= AoReceberAviso;
        LogScriptAplicado(logger, script.Nome);
    }

    private void RegistrarAviso(ScriptSql script, PostgresNotice aviso)
    {
        if (aviso.InvariantSeverity == "WARNING")
        {
            LogAvisoDoScript(logger, script.Nome, aviso.MessageText);
        }
    }

    private async Task AplicarComTentativasAsync(NpgsqlConnection conexao, ScriptSql script, CancellationToken cancellationToken)
    {
        int tentativa = 1;
        PostgresException? falha = await TentarAsync(conexao, script, tentativa, cancellationToken).ConfigureAwait(false);
        while (falha is not null && tentativa < Tentativas)
        {
            await Task.Delay(Pausa, cancellationToken).ConfigureAwait(false);
            tentativa++;
            falha = await TentarAsync(conexao, script, tentativa, cancellationToken).ConfigureAwait(false);
        }

        if (falha is not null)
        {
            throw new InvalidOperationException(
                $"Falha ao aplicar o script SQL '{script.Nome}': outra transação usava a tabela em todas as {Tentativas} tentativas.", falha);
        }
    }

    // Devolve a falha só quando ela vem da espera por outra transação; qualquer outra sobe.
    private async Task<PostgresException?> TentarAsync(
        NpgsqlConnection conexao, ScriptSql script, int tentativa, CancellationToken cancellationToken)
    {
        try
        {
            await ExecutarEmTransacaoAsync(conexao, script.Texto, cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (PostgresException excecao) when (EhEsperaEsgotada(excecao))
        {
            LogEsperaEsgotada(logger, script.Nome, tentativa, Tentativas, excecao.SqlState, excecao.Where);
            await RegistrarTransacoesAbertasAsync(conexao, script, cancellationToken).ConfigureAwait(false);
            return excecao;
        }
    }

    private static bool EhEsperaEsgotada(PostgresException excecao) =>
        excecao.SqlState is PostgresErrorCodes.LockNotAvailable or PostgresErrorCodes.DeadlockDetected;

    private async Task ExecutarEmTransacaoAsync(NpgsqlConnection conexao, string texto, CancellationToken cancellationToken)
    {
        NpgsqlTransaction transacao = await conexao.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transacao.ConfigureAwait(false))
        {
            await LimitarAEsperaAsync(conexao, transacao, cancellationToken).ConfigureAwait(false);
            NpgsqlCommand comando = new(texto, conexao, transacao);
            await using (comando.ConfigureAwait(false))
            {
                await comando.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            await transacao.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // O prazo vale só até o fim da transação.
    private async Task LimitarAEsperaAsync(NpgsqlConnection conexao, NpgsqlTransaction transacao, CancellationToken cancellationToken)
    {
        NpgsqlCommand comando = new("SELECT set_config('lock_timeout', $1, true)", conexao, transacao);
        await using (comando.ConfigureAwait(false))
        {
            comando.Parameters.Add(new NpgsqlParameter
            {
                Value = espera.EsperaPorTabelaEmUsoEmMilissegundos.ToString(CultureInfo.InvariantCulture),
            });
            await comando.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // Sem o texto da consulta, o usuário nem o endereço: eles podem trazer dado pessoal.
    private async Task RegistrarTransacoesAbertasAsync(NpgsqlConnection conexao, ScriptSql script, CancellationToken cancellationToken)
    {
        NpgsqlCommand comando = new(
            """
            SELECT coalesce(string_agg(format('pid=%s aplicacao=%s estado=%s duracao=%s', pid, application_name, state,
                       date_trunc('second', clock_timestamp() - xact_start)), '; ' ORDER BY xact_start), 'nenhuma')
            FROM (SELECT pid, application_name, state, xact_start FROM pg_stat_activity
                  WHERE datname = current_database() AND pid <> pg_backend_pid() AND xact_start IS NOT NULL
                  ORDER BY xact_start LIMIT 5) abertas
            """, conexao);
        await using (comando.ConfigureAwait(false))
        {
            string? abertas = (string?)await comando.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            LogTransacoesAbertas(logger, script.Nome, abertas);
        }
    }

    [LoggerMessage(EventId = 3021, Level = LogLevel.Information, Message = "Script SQL aplicado: {Script}.")]
    private static partial void LogScriptAplicado(ILogger logger, string script);

    [LoggerMessage(EventId = 3022, Level = LogLevel.Warning, Message = "Aviso do script SQL {Script}: {Aviso}")]
    private static partial void LogAvisoDoScript(ILogger logger, string script, string aviso);

    [LoggerMessage(
        EventId = 3023,
        Level = LogLevel.Warning,
        Message = "O script SQL {Script} esperou por uma tabela usada por outra transação e foi desfeito (tentativa {Tentativa} de {Tentativas}, código {Codigo}). Comando: {Comando}")]
    private static partial void LogEsperaEsgotada(
        ILogger logger, string script, int tentativa, int tentativas, string codigo, string? comando);

    [LoggerMessage(
        EventId = 3024,
        Level = LogLevel.Warning,
        Message = "Transações abertas há mais tempo quando o script SQL {Script} foi desfeito: {Transacoes}.")]
    private static partial void LogTransacoesAbertas(ILogger logger, string script, string? transacoes);
}
