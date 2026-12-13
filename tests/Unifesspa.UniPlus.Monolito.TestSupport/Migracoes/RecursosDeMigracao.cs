namespace Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

using System.Reflection;

public static class RecursosDeMigracao
{
    public const string IdentidadeDasBancas = "Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Scripts.010_identidade_unica_das_bancas.sql";

    public static async Task<string> LerAsync(Assembly assembly, string nome)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        string recurso = assembly.GetManifestResourceNames().Single(n => n.EndsWith(nome, StringComparison.Ordinal));
        await using Stream fluxo = assembly.GetManifestResourceStream(recurso)!;
        using StreamReader leitor = new(fluxo);
        return await leitor.ReadToEndAsync();
    }
}
