namespace Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using System.Reflection;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>Aplica os scripts necessários antes de migrar até uma versão específica nos testes.</summary>
public static class PreRequisitosDoBanco
{
    public static async Task AplicarAsync(DbContext contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        Assembly assembly = typeof(UniPlusDbContext).Assembly;
        foreach (string recurso in assembly.GetManifestResourceNames().Where(static nome => nome.Contains(".Scripts.Pre.", StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            await using Stream stream = assembly.GetManifestResourceStream(recurso)!;
            using var leitor = new StreamReader(stream);
            await contexto.Database.ExecuteSqlRawAsync(await leitor.ReadToEndAsync()).ConfigureAwait(false);
        }
    }
}
