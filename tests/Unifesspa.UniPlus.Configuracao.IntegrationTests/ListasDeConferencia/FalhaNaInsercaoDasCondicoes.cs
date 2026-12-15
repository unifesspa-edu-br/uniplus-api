namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ListasDeConferencia;

using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.Monolito.Persistencia;

internal sealed class FalhaNaInsercaoDasCondicoes : DbCommandInterceptor
{
    internal const string Mensagem = "Falha simulada na inserção das condições.";
    internal bool ListaInserida { get; private set; }
    internal bool ItemInserido { get; private set; }

    internal MonolitoDbContext CriarContexto(ConfiguracaoDbFixture fixture)
    {
        StubUserContext usuario = new("admin-a");
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString, postgres => postgres.MaxBatchSize(1))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, usuario),
                new AuditableInterceptor(TimeProvider.System, usuario), this).Options;
        return new MonolitoDbContext(opcoes);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains("INSERT INTO configuracao.condicoes_do_item_da_lista", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Mensagem);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        ListaInserida |= command.CommandText.Contains("INSERT INTO configuracao.listas_de_conferencia", StringComparison.OrdinalIgnoreCase);
        ItemInserido |= command.CommandText.Contains("INSERT INTO configuracao.itens_da_lista_de_conferencia", StringComparison.OrdinalIgnoreCase);
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }
}
