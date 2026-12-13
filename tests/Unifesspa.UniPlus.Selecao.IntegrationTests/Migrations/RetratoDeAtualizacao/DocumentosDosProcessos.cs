namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

internal static class DocumentosDosProcessos
{
    internal const string Psr = "psr-2027.configuracao.json";
    internal const string Medicina = "medicina-2027.configuracao.json";
    internal static IReadOnlyList<string> Nomes { get; } = [Psr, Medicina];
    internal static string Pasta => Environment.GetEnvironmentVariable("UNIPLUS_JSON_DOS_PROCESSOS")
        ?? throw new InvalidOperationException("Informe UNIPLUS_JSON_DOS_PROCESSOS.");
}
