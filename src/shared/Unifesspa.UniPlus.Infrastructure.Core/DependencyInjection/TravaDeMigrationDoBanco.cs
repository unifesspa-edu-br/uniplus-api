namespace Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;

using System.Globalization;

using Microsoft.Extensions.Logging;

using Npgsql;

/// <summary>
/// A trava de sessão que serializa, por banco, a subida dos módulos: quem a detém é o único processo aplicando scripts,
/// migrations e a etapa posterior. Vive numa conexão só dela, e é liberada ao descartar.
/// </summary>
internal sealed partial class TravaDeMigrationDoBanco : IAsyncDisposable
{
    // Diferente da chave que o provider Npgsql usa dentro do MigrateAsync, em outra conexão: chaves iguais fariam esta
    // subida esperar por si mesma.
    private const long Chave = 0x554E49504C555300L;

    // Identifica a espera em pg_stat_activity para quem confere as transações abertas antes de implantar.
    private const string NomeDaConexao = "uniplus-preparacao-do-banco";

    // O limite por comando que o banco tiver não pode encurtar esta espera.
    private const string PrazoDaEspera = "SELECT set_config('lock_timeout', $1, false), set_config('statement_timeout', '0', false)";

    private static readonly TimeSpan FolgaDoComando = TimeSpan.FromSeconds(30);

    private readonly NpgsqlConnection _conexao;
    private readonly ILogger _logger;

    private TravaDeMigrationDoBanco(NpgsqlConnection conexao, ILogger logger)
    {
        _conexao = conexao;
        _logger = logger;
    }

    public static async Task<TravaDeMigrationDoBanco> AdquirirAsync(
        string cadeiaDeConexao,
        EsperaNaPreparacaoDoBancoOptions espera,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        NpgsqlConnection conexao = NovaConexao(cadeiaDeConexao);
        try
        {
            await conexao.OpenAsync(cancellationToken).ConfigureAwait(false);
            await EsperarATravaAsync(conexao, espera, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await conexao.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        return new TravaDeMigrationDoBanco(conexao, logger);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await ExecutarAsync(_conexao, "SELECT pg_advisory_unlock($1)", Chave, prazo: null, CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (NpgsqlException excecao)
        {
            // A conexão perdida já liberou a trava no servidor; a falha original, se houver, não deve ser mascarada.
            LogFalhaAoLiberarATrava(_logger, excecao);
        }

        await _conexao.DisposeAsync().ConfigureAwait(false);
    }

    // Fora do conjunto de conexões reaproveitadas: fechar encerra a sessão, e com ela a trava e o prazo.
    private static NpgsqlConnection NovaConexao(string cadeiaDeConexao) =>
        new(new NpgsqlConnectionStringBuilder(cadeiaDeConexao) { Pooling = false, ApplicationName = NomeDaConexao }.ConnectionString);

    // O prazo é o do banco, que distingue a espera esgotada de uma falha de rede; o do comando só cobre o banco que não responde.
    private static async Task EsperarATravaAsync(
        NpgsqlConnection conexao, EsperaNaPreparacaoDoBancoOptions espera, CancellationToken cancellationToken)
    {
        string limite = espera.EsperaPorOutraInstanciaEmMilissegundos.ToString(CultureInfo.InvariantCulture);
        await ExecutarAsync(conexao, PrazoDaEspera, limite, prazo: null, cancellationToken)
            .ConfigureAwait(false);
        try
        {
            await ExecutarAsync(
                conexao, "SELECT pg_advisory_lock($1)", Chave, espera.EsperaMaximaPorOutraInstancia + FolgaDoComando, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (PostgresException excecao) when (excecao.SqlState == PostgresErrorCodes.LockNotAvailable)
        {
            throw new InvalidOperationException(MensagemDaEsperaEsgotada(espera), excecao);
        }
    }

    private static string MensagemDaEsperaEsgotada(EsperaNaPreparacaoDoBancoOptions espera) =>
        $"A preparação do banco esperou {espera.EsperaMaximaPorOutraInstancia:c} outra instância terminar de aplicar as migrations e desistiu. "
        + $"Para mudar o prazo, configure {EsperaNaPreparacaoDoBancoOptions.SectionName}:{nameof(EsperaNaPreparacaoDoBancoOptions.EsperaMaximaPorOutraInstancia)}.";

    private static async Task ExecutarAsync(
        NpgsqlConnection conexao, string comando, object parametro, TimeSpan? prazo, CancellationToken cancellationToken)
    {
        NpgsqlCommand cmd = new(comando, conexao);
        await using (cmd.ConfigureAwait(false))
        {
            cmd.CommandTimeout = prazo is null ? cmd.CommandTimeout : (int)Math.Ceiling(prazo.Value.TotalSeconds);
            cmd.Parameters.Add(new NpgsqlParameter { Value = parametro });
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    [LoggerMessage(
        EventId = 3020,
        Level = LogLevel.Warning,
        Message = "Falha ao liberar a trava de migration do banco; a conexão será descartada.")]
    private static partial void LogFalhaAoLiberarATrava(ILogger logger, Exception excecao);
}
