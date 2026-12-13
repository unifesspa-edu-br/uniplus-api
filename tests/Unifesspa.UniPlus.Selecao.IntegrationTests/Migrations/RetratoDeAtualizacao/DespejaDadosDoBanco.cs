namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

using Npgsql;

internal static class DespejaDadosDoBanco
{
    internal static async Task ExecutarAsync(string conexao, string pasta, string destino)
    {
        NpgsqlConnectionStringBuilder dados = new(conexao);
        string conteiner = (await DockerAsync("ps", "--filter", $"publish={dados.Port}", "--format", "{{.ID}}")).Trim();
        if (conteiner.Length == 0 || conteiner.Contains('\n', StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Não foi possível identificar o contêiner PostgreSQL pela porta da fixture.");
        }
        string versao = await VersaoAsync(conexao);
        List<ConferenciaDaTabela> tabelas = await ConferenciaDoRetrato.LerAsync(conexao);
        string sql = await DockerAsync(ArgumentosDoDespejo(conteiner, dados, tabelas));
        string cabecalho = await CabecalhoAsync(pasta, versao) + ConferenciaDoRetrato.Cabecalho(tabelas);
        string[] linhas = sql.Split('\n').Where(linha => !linha.StartsWith("\\restrict ", StringComparison.Ordinal)
            && !linha.StartsWith("\\unrestrict ", StringComparison.Ordinal)).ToArray();
        string despejo = TolerarConflitosDasSementes(string.Join('\n', linhas));
        await File.WriteAllTextAsync(destino, cabecalho + despejo + ConferenciaDoRetrato.Verificacao(tabelas), new UTF8Encoding(false));
    }

    private static string[] ArgumentosDoDespejo(string conteiner, NpgsqlConnectionStringBuilder dados, List<ConferenciaDaTabela> tabelas) =>
    [
        "exec", conteiner, "pg_dump", "--data-only", "--column-inserts",
        "--no-owner", "--no-privileges", "--username", dados.Username!, "--dbname", dados.Database!,
        .. tabelas.Where(tabela => tabela.Quantidade > 0).Select(tabela => "--table=" + tabela.Nome),
        "--table=selecao.numero_inscricao_seq",
    ];

    private static string TolerarConflitosDasSementes(string sql) => Regex.Replace(sql,
        @"(?ms)^INSERT INTO ([a-z_]+\.[a-z_]+) .*?\);$", correspondencia =>
            TabelasDoRetrato.ComSementeDaMigration.Contains(correspondencia.Groups[1].Value, StringComparer.Ordinal)
                ? correspondencia.Value[..^1] + " ON CONFLICT DO NOTHING;" : correspondencia.Value);

    private static async Task<string> DockerAsync(params string[] argumentos)
    {
        ProcessStartInfo inicio = new("docker") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argumento in argumentos) inicio.ArgumentList.Add(argumento);
        using Process processo = Process.Start(inicio) ?? throw new InvalidOperationException("Não foi possível iniciar docker.");
        Task<string> saida = processo.StandardOutput.ReadToEndAsync();
        Task<string> erro = processo.StandardError.ReadToEndAsync();
        await processo.WaitForExitAsync();
        if (processo.ExitCode != 0) throw new InvalidOperationException($"Docker falhou: {await erro}");
        return await saida;
    }

    private static async Task<string> VersaoAsync(string conexao)
    {
        await using NpgsqlConnection banco = new(conexao);
        await banco.OpenAsync();
        await using NpgsqlCommand comando = new("SHOW server_version", banco);
        return (string)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task<string> CabecalhoAsync(string pasta, string versao)
    {
        string commit = Variavel("UNIPLUS_COMMIT_DA_MAIN");
        string migration = Variavel("UNIPLUS_MIGRATION_DE_ORIGEM");
        StringBuilder cabecalho = new();
        cabecalho.AppendLine(CultureInfo.InvariantCulture, $"-- Commit da main: {commit}").AppendLine(CultureInfo.InvariantCulture, $"-- Migration de origem: {migration}")
            .AppendLine(CultureInfo.InvariantCulture, $"-- Relógio: {InstanteDoRetrato.Valor:yyyy-MM-dd'T'HH:mm:ss'Z'}").AppendLine(CultureInfo.InvariantCulture, $"-- PostgreSQL: {versao}");
        foreach (string arquivo in DocumentosDosProcessos.Nomes)
        {
            await using FileStream fluxo = File.OpenRead(CaminhoDoArquivoDoRetrato.Em(pasta, arquivo));
            cabecalho.AppendLine(CultureInfo.InvariantCulture, $"-- SHA-256 {arquivo}: {Convert.ToHexStringLower(await SHA256.HashDataAsync(fluxo))}");
        }
        return cabecalho.AppendLine().ToString();
    }

    private static string Variavel(string nome)
    {
        string valor = Environment.GetEnvironmentVariable(nome) ?? throw new InvalidOperationException($"Informe {nome}.");
        return valor.All(caractere => char.IsAsciiLetterOrDigit(caractere) || caractere == '_') && valor.Length > 0
            ? valor : throw new InvalidOperationException($"Valor inválido em {nome}.");
    }
}
