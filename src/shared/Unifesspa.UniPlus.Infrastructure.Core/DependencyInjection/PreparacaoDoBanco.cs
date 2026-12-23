namespace Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;

using System.Reflection;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using Npgsql;

/// <summary>
/// A preparação do banco, sempre na mesma ordem e sob a trava do banco: scripts <c>Pre</c>, migrations do EF, scripts pós e,
/// por fim, a etapa posterior. Roda também sem migration pendente.
/// </summary>
internal static class PreparacaoDoBanco
{
    public static async Task ExecutarAsync(
        DbContext contexto,
        ILogger logger,
        IReadOnlyList<Assembly> assembliesDosScripts,
        EsperaNaPreparacaoDoBancoOptions espera,
        Func<CancellationToken, Task>? etapaPosterior,
        CancellationToken cancellationToken)
    {
        await GarantirQueOBancoExisteAsync(contexto, cancellationToken).ConfigureAwait(false);
        string cadeia = CadeiaDeConexaoDe(contexto);
        IReadOnlyList<ScriptsSqlDoModulo> scripts = await LerScriptsAsync(assembliesDosScripts, cancellationToken)
            .ConfigureAwait(false);

        TravaDeMigrationDoBanco trava = await TravaDeMigrationDoBanco
            .AdquirirAsync(cadeia, espera, logger, cancellationToken)
            .ConfigureAwait(false);
        await using (trava.ConfigureAwait(false))
        {
            await AplicarFasesAsync(contexto, new ExecutorDeScriptsSql(cadeia, espera, logger), logger, scripts, etapaPosterior, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task AplicarFasesAsync(
        DbContext contexto,
        ExecutorDeScriptsSql executor,
        ILogger logger,
        IReadOnlyList<ScriptsSqlDoModulo> scripts,
        Func<CancellationToken, Task>? etapaPosterior,
        CancellationToken cancellationToken)
    {
        await executor.ExecutarAsync([.. scripts.SelectMany(s => s.Pre)], cancellationToken)
            .ConfigureAwait(false);
        await MigrationServiceCollectionExtensions.AplicarMigrationsPendentesAsync(contexto, logger, cancellationToken)
            .ConfigureAwait(false);
        await executor.ExecutarAsync([.. scripts.SelectMany(s => s.Pos)], cancellationToken)
            .ConfigureAwait(false);
        if (etapaPosterior is not null)
        {
            await etapaPosterior(cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<IReadOnlyList<ScriptsSqlDoModulo>> LerScriptsAsync(
        IReadOnlyList<Assembly> assemblies,
        CancellationToken cancellationToken)
    {
        List<ScriptsSqlDoModulo> scripts = [];
        foreach (Assembly assembly in assemblies)
        {
            scripts.Add(await ScriptsSqlDoModulo.DescobrirAsync(assembly, cancellationToken).ConfigureAwait(false));
        }

        return scripts;
    }

    // O MigrateAsync cria o banco ausente; a trava e os scripts Pre precisam dele antes disso.
    private static async Task GarantirQueOBancoExisteAsync(DbContext contexto, CancellationToken cancellationToken)
    {
        IRelationalDatabaseCreator criador = contexto.GetService<IRelationalDatabaseCreator>();
        if (!await criador.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            await CriarAceitandoACorridaAsync(criador, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task CriarAceitandoACorridaAsync(IRelationalDatabaseCreator criador, CancellationToken cancellationToken)
    {
        try
        {
            await criador.CreateAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (PostgresException excecao) when (EhCorridaDaCriacaoDoBanco(excecao))
        {
            // Outra réplica criou o banco entre a verificação e a criação: com o banco existindo, a trava serializa o resto.
            if (!await criador.ExistsAsync(cancellationToken).ConfigureAwait(false))
            {
                throw;
            }
        }
    }

    // Banco duplicado, ou a violação de unicidade do catálogo quando duas criações simultâneas colidem.
    private static bool EhCorridaDaCriacaoDoBanco(PostgresException excecao) =>
        excecao.SqlState is PostgresErrorCodes.DuplicateDatabase or PostgresErrorCodes.UniqueViolation;

    // A cadeia configurada, e não a da conexão do EF: depois de aberta, a conexão do Npgsql omite a senha.
    private static string CadeiaDeConexaoDe(DbContext contexto) =>
        contexto.Database.GetConnectionString()
        ?? throw new InvalidOperationException(
            $"O contexto '{contexto.GetType().Name}' não tem cadeia de conexão; a subida dos scripts SQL exige PostgreSQL.");
}
