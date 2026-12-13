namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

using System.Globalization;
using System.Text;

using Npgsql;

internal sealed record ConferenciaDaTabela(string Nome, long Quantidade, string Resumo);

internal static class ConferenciaDoRetrato
{
    internal static async Task<List<ConferenciaDaTabela>> LerAsync(string conexao)
    {
        await using NpgsqlConnection banco = new(conexao);
        await banco.OpenAsync();
        await using NpgsqlCommand fuso = new("SET TIME ZONE 'UTC'", banco);
        await fuso.ExecuteNonQueryAsync();
        List<ConferenciaDaTabela> tabelas = [];
        foreach (string nome in TabelasDoRetrato.Necessarias)
        {
            await using NpgsqlCommand comando = new(Consulta(nome), banco);
            await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
            await leitor.ReadAsync();
            tabelas.Add(new(nome, leitor.GetInt64(0), leitor.GetString(1)));
        }
        return tabelas;
    }

    internal static string Cabecalho(List<ConferenciaDaTabela> tabelas)
    {
        StringBuilder texto = new("-- Contagens de linhas por tabela:\n-- Tabela | Linhas\n");
        foreach (ConferenciaDaTabela tabela in tabelas)
        {
            texto.AppendLine(CultureInfo.InvariantCulture, $"-- {tabela.Nome} | {tabela.Quantidade}");
        }
        return texto.AppendLine().ToString();
    }

    internal static string Verificacao(List<ConferenciaDaTabela> tabelas)
    {
        StringBuilder texto = new("\nSET TIME ZONE 'UTC';\nDO $conferencia$\nDECLARE quantidade bigint; resumo text;\nBEGIN\n");
        foreach (ConferenciaDaTabela tabela in tabelas)
        {
            texto.AppendLine(CultureInfo.InvariantCulture, $"  SELECT * INTO quantidade, resumo FROM ({Consulta(tabela.Nome)}) AS conferencia;");
            texto.AppendLine(CultureInfo.InvariantCulture, $"  IF quantidade <> {tabela.Quantidade} OR resumo <> '{tabela.Resumo}' THEN RAISE EXCEPTION 'Dados divergentes: {tabela.Nome}'; END IF;");
        }
        return texto.AppendLine("END\n$conferencia$;").ToString();
    }

    private static string Consulta(string tabela) =>
        $"SELECT count(*), md5(coalesce(string_agg(md5(row_to_json(linha)::text), '' ORDER BY md5(row_to_json(linha)::text)), '')) FROM {tabela} AS linha";
}
