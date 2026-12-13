namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

internal static class CaminhoDoArquivoDoRetrato
{
    internal static string Em(string pasta, string arquivo) => Path.Join(pasta, arquivo);
}
